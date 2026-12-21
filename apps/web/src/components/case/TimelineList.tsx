import { TriangleAlert } from "lucide-react";
import type { TimelineView } from "@/lib/api";
import { formatEventDate, kindLabel } from "./caseFormat";

/** الخط الزمني الحقيقي للقضية، والتعارضات اللي الخوارزم لقاها. */
export function TimelineList({ timeline }: { timeline: TimelineView }) {
  const conflictIds = new Set(timeline.conflicts.flatMap((c) => c.eventIds));
  return (
    <div className="space-y-4">
      {timeline.conflicts.map((c, i) => (
        <p key={i} className="rounded-lg border border-amber-500/30 bg-amber-500/10 p-3 text-xs text-amber-300">
          <TriangleAlert size={12} className="ml-1 inline" /> {c.message}
        </p>
      ))}
      <ol className="relative mr-4 space-y-5 border-r-2 border-slate-800">
        {timeline.events.map((e) => {
          const conflict = conflictIds.has(e.id);
          return (
            <li key={e.id} className="relative pr-6">
              <div className={`absolute -right-[9px] top-1 h-4 w-4 rounded-full border-4 border-slate-900 ${conflict ? "bg-amber-500" : "bg-blue-600"}`} />
              <div className={`space-y-1 rounded-xl border p-3 ${conflict ? "border-amber-500/30 bg-amber-950/20" : "border-slate-800 bg-slate-900"}`}>
                <span className={`text-xs font-bold ${conflict ? "text-amber-400" : "text-blue-400"}`}>
                  {formatEventDate(e.date, e.hasTime)} • {kindLabel[e.kind] ?? e.kind}
                </span>
                <h4 className="text-sm font-semibold text-slate-200">{e.title}</h4>
                <p className="text-xs italic text-slate-400">«{e.quote}»</p>
                {e.document && <span className="text-[10px] text-blue-400">المصدر: {e.document}</span>}
              </div>
            </li>
          );
        })}
      </ol>
    </div>
  );
}
