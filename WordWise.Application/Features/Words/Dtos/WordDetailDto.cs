using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WordWise.Application.Features.Words.Dtos
{
    public class WordDetailDto
    {
        public Guid Id { get; set; }
        public string Text { get; set; } = string.Empty;
        public string Definition { get; set; } = string.Empty;
        public string? Ipa { get; set; }
        public string? PartOfSpeech { get; set; }
        public string? CefrLevel { get; set; }

        /// <summary>Kelimenin türlere göre ayrılmış tüm anlamları (like: fiil, edat, isim...). Veri yoksa boş; o zaman Definition gösterilir.</summary>
        public List<WordSenseGroupDto> Senses { get; set; } = new();

        /// <summary>Altyazıda tıklanan sözcük bu kelimenin çekimli/düzensiz bir biçimiyse (went → go) açıklaması. Önbelleğe girmez.</summary>
        public WordFormInfoDto? FormInfo { get; set; }

        /// <summary>Tıklanan sözcüğün (saw, left...) kendi başına da sözlükte anlamı varsa o sözcük.</summary>
        public string? AlsoEntryText { get; set; }

        public List<string> ExampleSentences { get; set; } = new();
        public List<string> Synonyms { get; set; } = new();
        public List<string> Antonyms { get; set; } = new();

        public string? Category { get; set; }

        /// <summary>Telaffuz ses dosyası olan aksanlar: "us" (Amerikan), "gb" (İngiliz). Dosya yoksa boş.</summary>
        public List<string> AudioAccents { get; set; } = new();

        /// <summary>İstek yapan üye bu kelimeyi kelime defterine kaydetmiş mi. Kullanıcıya özeldir, önbelleğe girmez.</summary>
        public bool IsSaved { get; set; }

        /// <summary>Önbellekteki ortak nesneyi değiştirmeden kullanıcıya özel alanları doldurabilmek için yüzeysel kopya.</summary>
        public WordDetailDto Clone() => (WordDetailDto)MemberwiseClone();

        public List<WordVideoDto> Videos { get; set; } = new();
    }
    public class WordSenseGroupDto
    {
        public string PartOfSpeech { get; set; } = string.Empty;
        public List<WordMeaningDto> Meanings { get; set; } = new();

        /// <summary>Bu türdeki Türkçe karşılıklar (sevmek, hoşlanmak...). Wiktionary çevirilerinden gelir; olmayabilir.</summary>
        public List<string> Turkish { get; set; } = new();
    }

    public class WordMeaningDto
    {
        public string Definition { get; set; } = string.Empty;
        public string? Example { get; set; }
    }

    public class WordFormInfoDto
    {
        /// <summary>Tıklanan biçim (went).</summary>
        public string Form { get; set; } = string.Empty;
        public string Base { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        /// <summary>Üç hal / çoğul özeti: "go – went – gone".</summary>
        public string? Summary { get; set; }
    }

    public class WordVideoDto
    {
        public Guid Id { get; set; }
        public string YoutubeId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? ChannelTitle { get; set; }
        public string? ThumbnailUrl { get; set; }
        public int StartSec { get; set; }
        public int EndSec { get; set; }
        public int DisplayOrder { get; set; }
    }
}
