/** للأقسام اللي لسه مااتبنتش: من غير أي بيانات وهمية. */
export function UnderDevelopment({ name }: { name: string }) {
  return (
    <div className="rounded-xl border border-dashed border-slate-700 bg-slate-900/40 p-8 text-center">
      <p className="text-sm font-semibold text-slate-300">قسم «{name}» تحت التطوير</p>
      <p className="mt-1 text-xs text-slate-500">هيتاح أول ما يخلص ويتجرّب.</p>
    </div>
  );
}
