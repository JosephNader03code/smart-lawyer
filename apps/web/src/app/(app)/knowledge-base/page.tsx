import { isApiEnabled } from "@/lib/api";
import { UnderDevelopment } from "@/components/UnderDevelopment";
import { ComingSoon, PageHeader } from "@/components/ui";

function DemoPage() {
  return (
    <section className="space-y-6">
      <PageHeader title="قاعدة معرفة المكتب" subtitle="مساحة خاصة لمكتبك يقرأ فيها النظام صيغك ونماذجك السابقة بأمان." />
      <ComingSoon milestone="M7">متاحة في باقة المكاتب بعد فترة التجربة.</ComingSoon>
    </section>
  );
}

export default function KnowledgeBasePage() {
  return isApiEnabled ? <UnderDevelopment name="قاعدة معرفة المكتب" /> : <DemoPage />;
}
