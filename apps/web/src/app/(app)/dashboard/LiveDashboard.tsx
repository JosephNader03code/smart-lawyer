"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { FilePlus2, FolderClosed, SearchCheck } from "lucide-react";
import { Card } from "@/components/ui";
import { ApiError, listCases, type CaseSummary } from "@/lib/api";

const dateFmt = new Intl.DateTimeFormat("ar-EG-u-nu-latn", { day: "numeric", month: "short", year: "numeric" });

/** لوحة التحكم ببيانات المستخدم الحقيقية: قضاياه وروابط سريعة. */
export function LiveDashboard() {
  const [cases, setCases] = useState<CaseSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    listCases()
      .then((c) => !cancelled && setCases(c))
      .catch((e) => !cancelled && setError(e instanceof ApiError ? e.message : "مقدرناش نوصل للسيرفر."));
    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <section className="space-y-6">
      <div className="rounded-2xl border border-blue-500/20 bg-gradient-to-l from-blue-900/40 via-navy-900 to-slate-900 p-6 shadow-xl">
        <h1 className="text-2xl font-bold text-white">مرحباً بك</h1>
        <p className="text-sm text-slate-400">
          {cases === null ? "..." : cases.length === 0 ? "ابدأ بإنشاء أول قضية أو اسأل سؤال قانوني." : `عندك ${cases.length} قضية.`}
        </p>
      </div>

      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Link href="/case-analysis" className="group rounded-xl border border-slate-800 bg-slate-800/50 p-4 hover:border-blue-500/50">
          <FilePlus2 size={22} className="mb-2 text-blue-400" />
          <p className="text-xs font-semibold text-slate-200">تحليل قضية</p>
          <p className="text-[10px] text-slate-500">ارفع المستندات واستخرج الخط الزمني والتناقضات</p>
        </Link>
        <Link href="/research" className="group rounded-xl border border-slate-800 bg-slate-800/50 p-4 hover:border-blue-500/50">
          <SearchCheck size={22} className="mb-2 text-cyan-400" />
          <p className="text-xs font-semibold text-slate-200">البحث القانوني</p>
          <p className="text-[10px] text-slate-500">إجابات من نصوص القانون بمصادرها</p>
        </Link>
      </div>

      <Card className="space-y-3">
        <h3 className="text-sm font-bold text-slate-200">قضاياك</h3>
        {error && <p className="text-xs text-red-400">{error}</p>}
        {cases?.length === 0 && <p className="text-xs text-slate-500">مفيش قضايا لسه.</p>}
        {cases?.map((c) => (
          <Link key={c.id} href="/case-analysis" className="flex items-center justify-between rounded-lg border border-slate-800 bg-slate-900 p-3 text-xs hover:border-blue-500/40">
            <span className="text-slate-200">
              <FolderClosed size={14} className="ml-2 inline text-blue-400" />
              {c.number} — {c.title}
            </span>
            <span className="text-slate-500">{c.documents} مستند • {dateFmt.format(new Date(c.createdAt))}</span>
          </Link>
        ))}
      </Card>
    </section>
  );
}
