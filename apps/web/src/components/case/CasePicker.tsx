"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ApiError, listCases, type CaseSummary } from "@/lib/api";

/**
 * اختيار قضية من قضايا المستخدم الحقيقية. لو مفيش قضايا، بيعرض رسالة ورابط لتحليل القضايا.
 * children بياخد رقم القضية المختارة.
 */
export function CasePicker({ children }: { children: (caseId: string) => React.ReactNode }) {
  const [cases, setCases] = useState<CaseSummary[] | null>(null);
  const [selected, setSelected] = useState("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    listCases()
      .then((list) => {
        if (cancelled) return;
        setCases(list);
        if (list.length > 0) setSelected(list[0].id);
      })
      .catch((e) => !cancelled && setError(e instanceof ApiError ? e.message : "مقدرناش نوصل للسيرفر."));
    return () => {
      cancelled = true;
    };
  }, []);

  if (error) return <p className="rounded-lg border border-red-500/30 bg-red-500/10 p-3 text-xs text-red-300">{error}</p>;
  if (!cases) return <p className="text-xs text-slate-500">بيحمّل...</p>;
  if (cases.length === 0) return <EmptyState text="مفيش قضايا لسه." />;

  return (
    <div className="space-y-4">
      <select
        value={selected}
        onChange={(e) => setSelected(e.target.value)}
        className="w-full rounded-lg border border-slate-800 bg-slate-900 px-3 py-2 text-xs text-slate-200 focus:border-blue-500 focus:outline-none sm:w-96"
      >
        {cases.map((c) => (
          <option key={c.id} value={c.id}>
            {c.number} — {c.title}
          </option>
        ))}
      </select>
      {selected && children(selected)}
    </div>
  );
}

export function EmptyState({ text }: { text: string }) {
  return (
    <div className="rounded-xl border border-dashed border-slate-700 bg-slate-900/40 p-6 text-center">
      <p className="text-sm font-semibold text-slate-300">{text}</p>
      <p className="mt-1 text-xs text-slate-500">
        ارفع مستندات القضية من{" "}
        <Link href="/case-analysis" className="text-blue-400 hover:underline">
          تحليل القضايا
        </Link>
        .
      </p>
    </div>
  );
}
