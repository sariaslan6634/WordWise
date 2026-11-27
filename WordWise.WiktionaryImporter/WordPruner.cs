using System.Data;
using Microsoft.Data.SqlClient;

namespace WordWise.WiktionaryImporter;

/// <summary>
/// Veri seti temizliği: sık kullanılan İngilizce kelime listesinde olmayan kelimeleri (nadir, egzotik, başka dilden ödünç alınmış...)
/// devre dışı bırakır (soft-delete: IsDeleted = 1; satırlar silinmez, geri alınabilir).
/// Korunanlar: Wiktionary dışından eklenenler, kullanıcıların defterindekiler, videosu olanlar ve onaylı video adayı olanlar.
/// Kullanım: --prune --wordlist liste.txt --connection "..." [--show araba,went] [--apply]
///   --apply olmadan sadece rapor verir (deneme modu).
/// </summary>
public static class WordPruner
{
    public sealed record Plan(int Total, int Kept, int Protected, List<(Guid Id, string Text)> Remove);

    /// <summary>Saf hesaplama (test edilebilir): listede olmayan ve korunmayan kelimeler silinecekler arasına girer.</summary>
    public static Plan MakePlan(IEnumerable<(Guid Id, string Text)> words, HashSet<string> keep, HashSet<Guid> protectedIds)
    {
        int total = 0, kept = 0, prot = 0;
        var remove = new List<(Guid, string)>();
        foreach (var (id, text) in words)
        {
            total++;
            if (keep.Contains(text)) { kept++; continue; }
            if (protectedIds.Contains(id)) { prot++; continue; }
            remove.Add((id, text));
        }
        return new Plan(total, kept, prot, remove);
    }

    /// <summary>Saf hesaplama: verilen "kaldırılacak" kelimelerden korunmayanlar devre dışı bırakılır (diğer tüm kelimeler kalır).</summary>
    public static Plan MakeRemovePlan(IEnumerable<(Guid Id, string Text)> words, HashSet<string> removeSet, HashSet<Guid> protectedIds)
    {
        int total = 0, kept = 0, prot = 0;
        var remove = new List<(Guid, string)>();
        foreach (var (id, text) in words)
        {
            total++;
            if (!removeSet.Contains(text)) { kept++; continue; }
            if (protectedIds.Contains(id)) { prot++; continue; }
            remove.Add((id, text));
        }
        return new Plan(total, kept, prot, remove);
    }

    /// <summary>Veritabanındaki (silinmemiş) tüm kelimeleri satır satır dosyaya yazar: dil tespiti betiğinin girdisi.</summary>
    public static int Export(string[] args)
    {
        string file = "", connectionString = Environment.GetEnvironmentVariable("WORDWISE_CONNECTION") ?? "";
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : "";
            switch (args[i])
            {
                case "--export-words": file = Next(); break;
                case "--connection": connectionString = Next(); break;
            }
        }
        if (string.IsNullOrWhiteSpace(file)) { Console.WriteLine("Hata: --export-words ile çıktı dosyasını verin."); return 1; }
        if (string.IsNullOrWhiteSpace(connectionString)) { Console.WriteLine("Hata: --connection verin (veya WORDWISE_CONNECTION ortam değişkenini ayarlayın)."); return 1; }

        using var conn = new SqlConnection(connectionString);
        conn.Open();
        using var cmd = new SqlCommand("SELECT [Text] FROM [Words] WHERE [IsDeleted] = 0 ORDER BY [Text]", conn) { CommandTimeout = 0 };
        using var reader = cmd.ExecuteReader();
        using var writer = new StreamWriter(file, false, new System.Text.UTF8Encoding(false));
        long count = 0;
        while (reader.Read()) { writer.Write(reader.GetString(0).ToLowerInvariant()); writer.Write('\n'); count++; }
        Console.WriteLine($"{count:N0} kelime yazıldı: {file}");
        return 0;
    }

    public static int Run(string[] args)
    {
        string wordList = "", removeList = "", categories = "", connectionString = Environment.GetEnvironmentVariable("WORDWISE_CONNECTION") ?? "", show = "";
        var apply = false;
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : "";
            switch (args[i])
            {
                case "--wordlist": wordList = Next(); break;
                case "--remove-list": removeList = Next(); break;
                case "--categories": categories = Next(); break;
                case "--connection": connectionString = Next(); break;
                case "--show": show = Next(); break;
                case "--apply": apply = true; break;
            }
        }
        var categoryNames = categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var categoryMode = categoryNames.Length > 0;
        if (categoryNames.Any(c => string.Equals(c, TopicCategories.General, StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine("Hata: \"General\" kategorisi kaldırılamaz (kelimelerin çoğu orada).");
            return 1;
        }
        var removeMode = categoryMode || !string.IsNullOrWhiteSpace(removeList);
        if (!categoryMode && (removeMode ? !File.Exists(removeList) : string.IsNullOrWhiteSpace(wordList) || !File.Exists(wordList)))
        {
            Console.WriteLine("Hata: --categories \"Biochemistry,Medicine\" (bu kategorilerdeki kelimeleri kaldır), --remove-list (tools/find-foreign-words.py listesi) ya da --wordlist (sadece bunlar kalsın) verin.");
            return 1;
        }
        if (string.IsNullOrWhiteSpace(connectionString)) { Console.WriteLine("Hata: --connection verin (veya WORDWISE_CONNECTION ortam değişkenini ayarlayın)."); return 1; }

        HashSet<string> keep = new(), remove = new();
        if (categoryMode)
        {
            // Kategorisi verilenlerden biri olan kelimeler kaldırma listesine alınır (korunanlar yine dokunulmaz).
            using var categoryConn = new SqlConnection(connectionString);
            categoryConn.Open();
            var names = string.Join(",", categoryNames.Select((_, i) => "@c" + i));
            using var categoryCmd = new SqlCommand($"SELECT [Text] FROM [Words] WHERE [IsDeleted] = 0 AND [Category] IN ({names})", categoryConn) { CommandTimeout = 0 };
            for (var i = 0; i < categoryNames.Length; i++) categoryCmd.Parameters.AddWithValue("@c" + i, categoryNames[i]);
            using var categoryReader = categoryCmd.ExecuteReader();
            while (categoryReader.Read()) remove.Add(categoryReader.GetString(0).ToLowerInvariant());
            Console.WriteLine($"Kategoriler ({string.Join(", ", categoryNames)}): {remove.Count:N0} kelime kaldırma listesinde.");
        }
        else if (removeMode)
        {
            // Satır: "kelime" ya da "kelime<TAB>dil<TAB>..." (ilk sütun kelimedir). '#' ile başlayan satırlar yorumdur.
            remove = File.ReadLines(removeList)
                .Where(l => l.Length > 0 && l[0] != '#')
                .Select(l => l.Split('\t')[0].Trim().ToLowerInvariant())
                .Where(l => l.Length > 0)
                .ToHashSet(StringComparer.Ordinal);
            if (remove.Count > 150_000)
            {
                Console.WriteLine($"Hata: kaldırma listesinde {remove.Count:N0} kelime var; bu çok fazla, yanlış dosya olabilir.");
                return 1;
            }
            Console.WriteLine($"Kaldırma listesi: {remove.Count:N0} kelime (İngilizce olmadığı düşünülenler).");
        }
        else
        {
            keep = File.ReadLines(wordList).Select(l => l.Trim().ToLowerInvariant()).Where(l => l.Length > 0).ToHashSet(StringComparer.Ordinal);
            if (keep.Count < 1000)
            {
                // Boş/bozuk listeyle bütün kelimeleri silmeyi engelle.
                Console.WriteLine($"Hata: listede sadece {keep.Count} kelime var (en az 1000 olmalı). Yanlış dosya olabilir.");
                return 1;
            }
            Console.WriteLine($"Kelime listesi: {keep.Count:N0} kelime.");
        }

        using var conn = new SqlConnection(connectionString);
        conn.Open();

        var words = new List<(Guid, string)>();
        using (var cmd = new SqlCommand("SELECT [Id], [Text] FROM [Words] WHERE [IsDeleted] = 0", conn) { CommandTimeout = 0 })
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) words.Add((reader.GetGuid(0), reader.GetString(1).ToLowerInvariant()));

        var protectedIds = new HashSet<Guid>();
        const string protectedSql =
            // Toplu içe aktarma (--publish) bütün kelimeleri onaylı/yayında yaptığı için bu bayraklar koruma sebebi SAYILMAZ.
            // Korunanlar: Wiktionary dışından (elle/API ile) eklenenler, kullanıcı defterindekiler, videosu olanlar, onaylı video adayı olanlar.
            "SELECT [Id] FROM [Words] WHERE [SourceProvider] IS NULL OR [SourceProvider] <> 'Wiktionary' " +
            "UNION SELECT [WordId] FROM [UserWords] " +
            "UNION SELECT [WordId] FROM [Videos] WHERE [IsDeleted] = 0 " +
            "UNION SELECT [WordId] FROM [VideoCandidates] WHERE [IsApproved] = 1";
        using (var cmd = new SqlCommand(protectedSql, conn) { CommandTimeout = 0 })
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) protectedIds.Add(reader.GetGuid(0));

        var plan = removeMode ? MakeRemovePlan(words, remove, protectedIds) : MakePlan(words, keep, protectedIds);
        Console.WriteLine($"Toplam {plan.Total:N0} kelime · {(removeMode ? "kalan" : "listede olduğu için kalan")} {plan.Kept:N0} · korunan (elle eklenen/defterde/videolu) {plan.Protected:N0} · devre dışı bırakılacak {plan.Remove.Count:N0}");

        foreach (var name in show.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var lower = name.ToLowerInvariant();
            var found = words.Any(w => w.Item2 == lower);
            var removed = plan.Remove.Any(r => r.Text == lower);
            Console.WriteLine($"  {name}: {(!found ? "veritabanında yok" : removed ? "DEVRE DIŞI BIRAKILACAK" : "kalacak")}");
        }

        var rng = new Random(1);
        Console.WriteLine("Devre dışı bırakılacaklardan örnekler: " + string.Join(", ", plan.Remove.OrderBy(_ => rng.Next()).Take(40).Select(r => r.Text)));

        if (!apply)
        {
            Console.WriteLine("Deneme modu: hiçbir şey değiştirilmedi. Uygulamak için aynı komuta --apply ekle.");
            return 0;
        }

        var undoFile = $"pruned-words-{DateTime.UtcNow:yyyyMMdd-HHmmss}.txt";
        File.WriteAllLines(undoFile, plan.Remove.Select(r => $"{r.Id}\t{r.Text}"));

        using (var create = new SqlCommand("CREATE TABLE #PruneStage ([Id] uniqueidentifier NOT NULL PRIMARY KEY)", conn)) create.ExecuteNonQuery();

        long updated = 0;
        foreach (var batch in plan.Remove.Chunk(5000))
        {
            var table = new DataTable();
            table.Columns.Add("Id", typeof(Guid));
            foreach (var (id, _) in batch) table.Rows.Add(id);
            using (var bulk = new SqlBulkCopy(conn) { DestinationTableName = "#PruneStage", BulkCopyTimeout = 0 })
            {
                bulk.ColumnMappings.Add("Id", "Id");
                bulk.WriteToServer(table);
            }
            using var update = new SqlCommand(
                "UPDATE w SET w.[IsDeleted] = 1, w.[UpdatedAt] = SYSUTCDATETIME() FROM [Words] w JOIN #PruneStage s ON w.[Id] = s.[Id]; " +
                "DECLARE @n int = @@ROWCOUNT; TRUNCATE TABLE #PruneStage; SELECT @n;", conn) { CommandTimeout = 0 };
            updated += Convert.ToInt32(update.ExecuteScalar());
            Console.WriteLine($"{updated:N0} / {plan.Remove.Count:N0} kelime devre dışı bırakıldı...");
        }

        Console.WriteLine($"Bitti. {updated:N0} kelime IsDeleted=1 yapıldı. Geri almak için: kimlikler '{undoFile}' dosyasında; " +
                          "örn. UPDATE Words SET IsDeleted = 0 WHERE Id IN (...).");
        return 0;
    }
}
