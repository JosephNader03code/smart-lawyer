import { PageHeader } from "@/components/ui";
import { isApiEnabled } from "@/lib/api";
import { AdminPanel } from "./AdminPanel";

export default function AdminPage() {
  return (
    <section className="space-y-6">
      <PageHeader title="لوحة الأدمن" subtitle="التحكم في الحسابات والتسجيل." />
      {isApiEnabled ? <AdminPanel /> : <p className="text-xs text-slate-500">لوحة الأدمن محتاجة السيرفر وتسجيل الدخول.</p>}
    </section>
  );
}
