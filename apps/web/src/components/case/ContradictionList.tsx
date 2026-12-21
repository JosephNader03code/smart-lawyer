import type { ContradictionView } from "@/lib/api";

/** التناقضات الحقيقية بين مستندات القضية، ومع كل طرف الجملة اللي اتاخد منها. */
export function ContradictionList({ items }: { items: ContradictionView[] }) {
  return (
    <div className="space-y-5">
      {items.map((c, i) => (
        <div key={i} className="space-y-2">
          <p className="text-xs font-bold text-amber-400">{c.explanation}</p>
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
            {[c.first, c.second].map((side, j) => (
              <div key={j} className="space-y-1 rounded-lg border border-slate-800 bg-slate-900 p-3 text-xs">
                <span className="block font-bold text-slate-300">{side.document}</span>
                <p className="italic text-slate-400">«{side.quote}»</p>
              </div>
            ))}
          </div>
        </div>
      ))}
    </div>
  );
}
