/** Wiktionary tür adı → Türkçe karşılık (like: fiil / edat / isim ...). */
const labels: Record<string, string> = {
  noun: "isim",
  verb: "fiil",
  adjective: "sıfat",
  adverb: "zarf",
  preposition: "edat",
  conjunction: "bağlaç",
  pronoun: "zamir",
  interjection: "ünlem",
  determiner: "belirleyici",
  numeral: "sayı",
};

export function posLabel(pos: string | null | undefined): string {
  if (!pos) return "";
  const turkish = labels[pos.toLowerCase()];
  return turkish ? `${turkish} · ${pos}` : pos;
}
