using System.Data;
using Microsoft.Data.SqlClient;

namespace WordWise.WiktionaryImporter;

/// <summary>
/// Veritabanındaki kelimelere Wiktionary'den TÜM anlamlarını (tür tür) ve Türkçe karşılıklarını yazar (Words.SensesJson).
/// Kelime eklemez/silmez; sadece SensesJson'u günceller. Önce migration ile SensesJson sütunu eklenmiş olmalıdır.
/// Kullanım: --senses --file raw-wiktextract-data.jsonl --connection "..." [--limit N] [--dry-run] [--all]
///   --all: sadece yayındaki değil, veritabanındaki tüm kelimeler (varsayılan: silinmemiş tüm kelimeler).
/// </summary>
public static class SenseEnricher
{
    public static int Run(string[] args)
    {
        string file = "", connectionString = Environment.GetEnvironmentVariable("WORDWISE_CONNECTION") ?? "";
        long limit = 0;
        var dryRun = false;
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : "";
            switch (args[i])
            {
                case "--file": file = Next(); break;
                case "--connection": connectionString = Next(); break;
                case "--limit": long.TryParse(Next(), out limit); break;
                case "--dry-run": dryRun = true; break;
            }
        }
        if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) { Console.WriteLine("Hata: --file ile var olan bir .jsonl dosyası verin."); return 1; }
        if (!dryRun && string.IsNullOrWhiteSpace(connectionString)) { Console.WriteLine("Hata: --connection verin (veya WORDWISE_CONNECTION). Deneme için --dry-run kullanın."); return 1; }

        var cancelled = false;
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancelled = true; Console.WriteLine("\nDurduruluyor; mevcut paket yazılıp çıkılacak..."); };

        SqlConnection? conn = null;
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!dryRun)
        {
            conn = new SqlConnection(connectionString);
            conn.Open();
            using var cmd = new SqlCommand("SELECT [Text] FROM [Words] WHERE [IsDeleted] = 0", conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) wanted.Add(reader.GetString(0));
            Console.WriteLine($"Veritabanında {wanted.Count:N0} kelime var; bunların anlamları güncellenecek.");
            using var create = new SqlCommand("CREATE TABLE #SenseStage ([Text] nvarchar(100) NOT NULL, [SensesJson] nvarchar(max) NOT NULL)", conn);
            create.ExecuteNonQuery();
        }

        var stage = new DataTable();
        stage.Columns.Add("Text", typeof(string));
        stage.Columns.Add("SensesJson", typeof(string));

        long lines = 0, words = 0, updated = 0;
        var started = DateTime.UtcNow;
        string? currentWord = null;
        var currentEntries = new List<SenseEntry>();

        void FlushWord()
        {
            if (currentWord is null) return;
            var json = SenseBuilder.Build(currentEntries);
            currentEntries.Clear();
            var text = currentWord;
            currentWord = null;
            if (json is null) return;
            if (!dryRun && !wanted.Contains(text)) return;

            words++;
            if (dryRun)
            {
                if (words <= 5) Console.WriteLine($"  {text}: {json}");
            }
            else
            {
                stage.Rows.Add(text, json);
                if (stage.Rows.Count >= 5000) updated += Apply(conn!, stage);
            }
        }

        using var input = new StreamReader(file, System.Text.Encoding.UTF8, true, 1 << 20);
        string? line;
        while (!cancelled && (line = input.ReadLine()) is not null)
        {
            lines++;
            if (lines % 500_000 == 0)
                Console.WriteLine($"{lines:N0} satır okundu · {words:N0} kelime hazır · {updated:N0} güncellendi · {(DateTime.UtcNow - started):hh\\:mm\\:ss}");

            var entry = WiktionaryParser.ParseSenseEntry(line);
            if (entry is null) continue;
            // Aynı kelimenin girdileri dosyada art arda gelir: kelime değişince biriken girdiler birleştirilip yazılır.
            if (!string.Equals(entry.Text, currentWord, StringComparison.Ordinal)) FlushWord();
            currentWord = entry.Text;
            currentEntries.Add(entry);
            if (limit > 0 && words >= limit) break;
        }
        FlushWord();
        if (!dryRun && stage.Rows.Count > 0) updated += Apply(conn!, stage);
        conn?.Dispose();

        Console.WriteLine($"Bitti. {lines:N0} satır okundu, {words:N0} kelimenin anlamları hazırlandı, {updated:N0} kelime güncellendi{(dryRun ? " (dry-run: hiçbir şey yazılmadı)" : "")}.");
        return 0;
    }

    private static int Apply(SqlConnection conn, DataTable stage)
    {
        using (var bulk = new SqlBulkCopy(conn) { DestinationTableName = "#SenseStage", BulkCopyTimeout = 0 })
        {
            bulk.ColumnMappings.Add("Text", "Text");
            bulk.ColumnMappings.Add("SensesJson", "SensesJson");
            bulk.WriteToServer(stage);
        }
        stage.Clear();
        using var update = new SqlCommand(
            "UPDATE w SET w.[SensesJson] = s.[SensesJson], w.[UpdatedAt] = SYSUTCDATETIME() FROM [Words] w JOIN #SenseStage s ON w.[Text] = s.[Text]; " +
            "DECLARE @n int = @@ROWCOUNT; TRUNCATE TABLE #SenseStage; SELECT @n;", conn) { CommandTimeout = 0 };
        return Convert.ToInt32(update.ExecuteScalar());
    }
}
