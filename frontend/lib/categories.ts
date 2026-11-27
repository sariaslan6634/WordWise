// DB'de kategori adları İngilizce (sabit anahtar) tutulur; Türkçe karşılığı sadece ekranda gösterilir.
const labels: Record<string, string> = {
  General: "Genel", Biochemistry: "Biyokimya", Chemistry: "Kimya", Medicine: "Tıp", Anatomy: "Anatomi", Biology: "Biyoloji",
  Botany: "Botanik", Zoology: "Zooloji", Geology: "Jeoloji", Geography: "Coğrafya", Astronomy: "Astronomi", Physics: "Fizik",
  Mathematics: "Matematik", Computing: "Bilgisayar", Engineering: "Mühendislik", Law: "Hukuk", Economics: "Ekonomi",
  Politics: "Siyaset", Military: "Askeri", Religion: "Din", Mythology: "Mitoloji", History: "Tarih", Linguistics: "Dilbilim",
  Philosophy: "Felsefe", Psychology: "Psikoloji", Sociology: "Sosyoloji", Music: "Müzik", Art: "Sanat", Architecture: "Mimari",
  Literature: "Edebiyat", Sports: "Spor", Games: "Oyun", Food: "Yemek", Nautical: "Denizcilik", Aviation: "Havacılık",
  Transport: "Ulaşım", Agriculture: "Tarım", Fashion: "Giyim", Construction: "İnşaat", Mining: "Madencilik",
  Telecommunications: "Haberleşme", Media: "Medya", Education: "Eğitim", "(none)": "Kategorisiz",
};

/** İngilizce kategori anahtarının Türkçe gösterimi; bilinmeyen kategoriler olduğu gibi gösterilir. */
export function categoryLabel(name?: string | null): string {
  if (!name) return labels.General;
  return labels[name] ?? name;
}
