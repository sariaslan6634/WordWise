using System.Data;
using Microsoft.Data.SqlClient;

namespace WordWise.WiktionaryImporter;

/// <summary>
/// Words.Category alanını Wiktionary'nin konu etiketlerinden doldurur (Biochemistry, Medicine, Law... ya da "General").
/// Varsayılan olarak sadece Category'si boş olan kelimelere yazar (elle girilmiş kategorilere dokunmaz); --overwrite ile hepsinin üzerine yazar.
/// Kullanım: --categorize --file raw-wiktextract-data.jsonl --connection "..." [--dry-run] [--limit N] [--overwrite]
/// </summary>
public static class CategoryEnricher
{
    public static int Run(string[] args)
    {
        string file = "", connectionString = Environment.GetEnvironmentVariable("WORDWISE_CONNECTION") ?? "";
        long limit = 0;
        bool dryRun = false, overwrite = false;
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : "";
            switch (args[i])
            {
                case "--file": file = Next(); break;
                case "--connection": connectionString = Next(); break;
                case "--limit": long.TryParse(Next(), out limit); break;
                case "--dry-run": dryRun = true; break;
                case "--overwrite": overwrite = true; break;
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
            using (var cmd = new SqlCommand("SELECT [Text] FROM [Words] WHERE [IsDeleted] = 0", conn))
            using (var reader = cmd.ExecuteReader())
                while (reader.Read()) wanted.Add(reader.GetString(0));
            Console.WriteLine($"Veritabanında {wanted.Count:N0} kelime var; kategorileri belirlenecek{(overwrite ? " (mevcut kategorilerin üzerine yazılacak)" : " (sadece kategorisi boş olanlar)")}.");
            using var create = new SqlCommand("CREATE TABLE #CategoryStage ([Text] nvarchar(100) NOT NULL, [Category] nvarchar(100) NOT NULL)", conn);
            create.ExecuteNonQuery();
        }

        var stage = new DataTable();
        stage.Columns.Add("Text", typeof(string));
        stage.Columns.Add("Category", typeof(string));

        long lines = 0, words = 0, updated = 0;
        var perCategory = new Dictionary<string, int>();
        var started = DateTime.UtcNow;
        string? currentWord = null;
        var currentEntries = new List<TopicEntry>();

        void FlushWord()
        {
            if (currentWord is null) return;
            var text = currentWord;
            currentWord = null;
            var category = TopicCategories.Decide(currentEntries);
            currentEntries.Clear();
            if (!dryRun && !wanted.Contains(text)) return;

            words++;
            perCategory[category] = perCategory.GetValueOrDefault(category) + 1;
            if (dryRun)
            {
                if (category != TopicCategories.General && perCategory[category] <= 3) Console.WriteLine($"  {text}: {category}");
            }
            else
            {
                stage.Rows.Add(text, category);
                if (stage.Rows.Count >= 5000) updated += Apply(conn!, stage, overwrite);
            }
        }

        using var input = new StreamReader(file, System.Text.Encoding.UTF8, true, 1 << 20);
        string? line;
        while (!cancelled && (line = input.ReadLine()) is not null)
        {
            lines++;
            if (lines % 500_000 == 0)
                Console.WriteLine($"{lines:N0} satır okundu · {words:N0} kelime sınıflandı · {updated:N0} güncellendi · {(DateTime.UtcNow - started):hh\\:mm\\:ss}");

            var entry = WiktionaryParser.ParseTopicEntry(line);
            if (entry is null) continue;
            // Aynı kelimenin girdileri dosyada art arda gelir: kelime değişince biriken girdiler birleştirilip karara bağlanır.
            if (!string.Equals(entry.Text, currentWord, StringComparison.Ordinal)) FlushWord();
            currentWord = entry.Text;
            currentEntries.Add(entry);
            if (limit > 0 && words >= limit) break;
        }
        FlushWord();
        if (!dryRun && stage.Rows.Count > 0) updated += Apply(conn!, stage, overwrite);
        conn?.Dispose();

        Console.WriteLine($"Bitti. {lines:N0} satır okundu, {words:N0} kelime sınıflandı, {updated:N0} kelime güncellendi{(dryRun ? " (dry-run: hiçbir şey yazılmadı)" : "")}.");
        Console.WriteLine("Kategoriler: " + string.Join(", ", perCategory.OrderByDescending(p => p.Value).Take(25).Select(p => $"{p.Key}={p.Value:N0}")));
        return 0;
    }

    private static int Apply(SqlConnection conn, DataTable stage, bool overwrite)
    {
        using (var bulk = new SqlBulkCopy(conn) { DestinationTableName = "#CategoryStage", BulkCopyTimeout = 0 })
        {
            bulk.ColumnMappings.Add("Text", "Text");
            bulk.ColumnMappings.Add("Category", "Category");
            bulk.WriteToServer(stage);
        }
        stage.Clear();
        var condition = overwrite ? "" : " AND (w.[Category] IS NULL OR w.[Category] = N'')";
        using var update = new SqlCommand(
            "UPDATE w SET w.[Category] = s.[Category], w.[UpdatedAt] = SYSUTCDATETIME() FROM [Words] w JOIN #CategoryStage s ON w.[Text] = s.[Text] WHERE 1 = 1" + condition + "; " +
            "DECLARE @n int = @@ROWCOUNT; TRUNCATE TABLE #CategoryStage; SELECT @n;", conn) { CommandTimeout = 0 };
        return Convert.ToInt32(update.ExecuteScalar());
    }
}
