"use client";

import { useEffect, useState } from "react";
import { Card } from "@/components/ui";
import {
  adminGetSettings, adminListUsers, adminSetFeature, adminSetSignupsOpen, adminSetStatus, ApiError, getFeatures,
  type AdminUser, type FeatureView,
} from "@/lib/api";

const statusView: Record<AdminUser["status"], { text: string; cls: string }> = {
  Active: { text: "نشط", cls: "text-emerald-400 border-emerald-500/20 bg-emerald-500/10" },
  Pending: { text: "مستني موافقة", cls: "text-amber-400 border-amber-500/20 bg-amber-500/10" },
  Disabled: { text: "موقوف", cls: "text-red-400 border-red-500/20 bg-red-500/10" },
};

const dateFmt = new Intl.DateTimeFormat("ar-EG-u-nu-latn", { day: "numeric", month: "short", year: "numeric" });

export function AdminPanel() {
  const [users, setUsers] = useState<AdminUser[] | null>(null);
  const [signupsOpen, setSignupsOpen] = useState<boolean | null>(null);
  const [features, setFeatures] = useState<FeatureView[]>([]);
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    Promise.all([adminListUsers(), adminGetSettings(), getFeatures()])
      .then(([u, s, f]) => {
        if (cancelled) return;
        setUsers(u);
        setSignupsOpen(s.signupsOpen);
        setFeatures(f);
      })
      .catch((e) => !cancelled && setError(e instanceof ApiError ? e.message : "مقدرناش نوصل للسيرفر."));
    return () => {
      cancelled = true;
    };
  }, []);

  async function run(key: string, action: () => Promise<void>) {
    setBusy(key);
    setError(null);
    try {
      await action();
    } catch (e) {
      setError(e instanceof ApiError ? e.message : "حصل خطأ. جرّب تاني.");
    } finally {
      setBusy(null);
    }
  }

  const setStatus = (u: AdminUser, status: AdminUser["status"]) =>
    run(u.userId, async () => {
      const updated = await adminSetStatus(u.userId, status);
      setUsers((list) => list?.map((x) => (x.userId === u.userId ? { ...x, status: updated.status, statusChangedAt: updated.statusChangedAt } : x)) ?? null);
    });

  if (error && !users) return <p className="rounded-lg border border-red-500/30 bg-red-500/10 p-3 text-xs text-red-300">{error}</p>;
  if (!users || signupsOpen === null) return <p className="text-xs text-slate-500">بيحمّل...</p>;

  const pending = users.filter((u) => u.status === "Pending").length;

  return (
    <div className="space-y-6">
      {error && <p className="rounded-lg border border-red-500/30 bg-red-500/10 p-3 text-xs text-red-300">{error}</p>}

      <Card className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h3 className="text-sm font-bold text-slate-200">التسجيل</h3>
          <p className="text-xs text-slate-400">
            {signupsOpen
              ? "مفتوح: أي حساب جديد بيشتغل على طول."
              : "مقفول: أي حساب جديد بيستنى موافقتك قبل ما يقدر يستخدم المنصة."}
          </p>
        </div>
        <button
          disabled={busy !== null}
          onClick={() => run("signups", async () => setSignupsOpen((await adminSetSignupsOpen(!signupsOpen)).signupsOpen))}
          className={`shrink-0 rounded-lg px-4 py-2 text-xs font-bold text-white disabled:opacity-50 ${signupsOpen ? "bg-red-600 hover:bg-red-500" : "bg-emerald-600 hover:bg-emerald-500"}`}
        >
          {signupsOpen ? "اقفل التسجيل" : "افتح التسجيل"}
        </button>
      </Card>

      <Card className="space-y-3">
        <div>
          <h3 className="text-sm font-bold text-slate-200">الأقسام الظاهرة للمستخدمين</h3>
          <p className="text-xs text-slate-400">إنت كأدمن شايف كل الأقسام. القسم المخفي مابيظهرش لأي مستخدم تاني، والسيرفر بيرفضه.</p>
        </div>
        <div className="divide-y divide-slate-800">
          {features.map((f) => (
            <div key={f.key} className="flex items-center justify-between gap-3 py-2 text-xs">
              <div className="flex items-center gap-2">
                <span className="text-slate-200">{f.name}</span>
                <span className={`rounded-full border px-2 py-0.5 text-[10px] ${f.ready ? "border-emerald-500/20 bg-emerald-500/10 text-emerald-400" : "border-slate-700 bg-slate-800 text-slate-400"}`}>
                  {f.ready ? "جاهز" : "تحت التطوير"}
                </span>
              </div>
              <button
                disabled={busy !== null}
                onClick={() => run(`f-${f.key}`, async () => setFeatures(await adminSetFeature(f.key, !f.visible)))}
                className={`shrink-0 rounded px-3 py-1 font-bold text-white disabled:opacity-50 ${f.visible ? "bg-slate-700 hover:bg-slate-600" : "bg-blue-600 hover:bg-blue-500"}`}
              >
                {f.visible ? "إخفاء" : "إظهار"}
              </button>
            </div>
          ))}
        </div>
      </Card>

      <Card className="space-y-3">
        <h3 className="text-sm font-bold text-slate-200">
          الحسابات ({users.length}){pending > 0 && <span className="mr-2 text-amber-400">• {pending} مستني موافقة</span>}
        </h3>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[560px] text-right text-xs">
            <thead className="border-b border-slate-800 text-slate-400">
              <tr>
                <th className="p-2 font-semibold">الإيميل</th>
                <th className="p-2 font-semibold">الحالة</th>
                <th className="p-2 font-semibold">التسجيل</th>
                <th className="p-2 font-semibold">إجراء</th>
              </tr>
            </thead>
            <tbody>
              {users.map((u) => (
                <tr key={u.userId} className="border-b border-slate-800/60 last:border-0">
                  <td className="p-2 text-slate-200" dir="ltr">
                    {u.email}
                    {u.isAdmin && <span className="ml-2 rounded bg-blue-500/20 px-1 text-[10px] text-blue-300">أدمن</span>}
                  </td>
                  <td className="p-2">
                    <span className={`rounded-full border px-2 py-0.5 ${statusView[u.status].cls}`}>{statusView[u.status].text}</span>
                  </td>
                  <td className="p-2 text-slate-400">{dateFmt.format(new Date(u.createdAt))}</td>
                  <td className="p-2">
                    {u.isAdmin ? (
                      <span className="text-slate-600">—</span>
                    ) : (
                      <div className="flex gap-2">
                        {u.status !== "Active" && (
                          <button disabled={busy !== null} onClick={() => setStatus(u, "Active")} className="rounded bg-emerald-600 px-2 py-1 text-white disabled:opacity-50">
                            {u.status === "Pending" ? "موافقة" : "تفعيل"}
                          </button>
                        )}
                        {u.status !== "Disabled" && (
                          <button disabled={busy !== null} onClick={() => setStatus(u, "Disabled")} className="rounded bg-red-600 px-2 py-1 text-white disabled:opacity-50">
                            إيقاف
                          </button>
                        )}
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  );
}
