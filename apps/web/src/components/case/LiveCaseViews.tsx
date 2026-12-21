"use client";

import { useEffect, useState } from "react";
import { ApiError, getContradictions, getTimeline, type ContradictionView, type TimelineView } from "@/lib/api";
import { CasePicker, EmptyState } from "./CasePicker";
import { ContradictionList } from "./ContradictionList";
import { TimelineList } from "./TimelineList";

function useCaseData<T>(caseId: string, load: (id: string) => Promise<T>) {
  const [state, setState] = useState<{ id: string; data?: T; error?: string } | null>(null);
  useEffect(() => {
    let cancelled = false;
    load(caseId)
      .then((data) => !cancelled && setState({ id: caseId, data }))
      .catch((e) => !cancelled && setState({ id: caseId, error: e instanceof ApiError ? e.message : "مقدرناش نوصل للسيرفر." }));
    return () => {
      cancelled = true;
    };
  }, [caseId, load]);
  return state?.id === caseId ? state : null;
}

function CaseTimeline({ caseId }: { caseId: string }) {
  const s = useCaseData(caseId, getTimeline);
  if (!s) return <p className="text-xs text-slate-500">بيحمّل...</p>;
  if (s.error) return <p className="text-xs text-red-400">{s.error}</p>;
  const t = s.data as TimelineView;
  return t.events.length === 0 ? <EmptyState text="مفيش أحداث بتواريخ في مستندات القضية دي لسه." /> : <TimelineList timeline={t} />;
}

function CaseContradictions({ caseId }: { caseId: string }) {
  const s = useCaseData(caseId, getContradictions);
  if (!s) return <p className="text-xs text-slate-500">بيحمّل...</p>;
  if (s.error) return <p className="text-xs text-red-400">{s.error}</p>;
  const items = s.data as ContradictionView[];
  return items.length === 0 ? <EmptyState text="مالقيناش تناقضات بين مستندات القضية دي." /> : <ContradictionList items={items} />;
}

export function LiveTimeline() {
  return <CasePicker>{(id) => <CaseTimeline caseId={id} />}</CasePicker>;
}

export function LiveContradictions() {
  return <CasePicker>{(id) => <CaseContradictions caseId={id} />}</CasePicker>;
}
