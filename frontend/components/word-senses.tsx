import { posLabel } from "@/lib/pos";
import type { WordDetail } from "@/lib/contracts";

/**
 * Kelimenin tüm anlamlarını türlere ayırarak gösterir (like → fiil: sevmek · edat: gibi ...).
 * Anlam verisi yoksa (eski kayıtlar) tek anlamı gösterir.
 */
export default function WordSenses({ word, maxExamples = 1 }: { word: WordDetail; maxExamples?: number }) {
  const groups = word.senses ?? [];
  if (groups.length === 0) return <p className="word-panel-def">{word.definition}</p>;

  return <div className="word-senses">
    {groups.map((group) => <section className="word-sense-group" key={group.partOfSpeech}>
      <h3><span className="word-sense-pos">{posLabel(group.partOfSpeech)}</span>{group.turkish.length > 0 && <span className="word-sense-tr" title="Türkçe karşılıkları">{group.turkish.join(", ")}</span>}</h3>
      <ol>{group.meanings.map((meaning, index) => <li key={`${group.partOfSpeech}-${index}`}>
        <span>{meaning.definition}</span>
        {meaning.example && index < maxExamples + 1 && <em>“{meaning.example}”</em>}
      </li>)}</ol>
    </section>)}
  </div>;
}
