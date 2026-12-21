export const kindLabel: Record<string, string> = {
  signing: "توقيع", delivery: "تسليم", notice: "إخطار", incident: "حادث", payment: "دفع", hearing: "جلسة", other: "حدث",
};

export function formatEventDate(iso: string, hasTime: boolean) {
  const d = new Date(iso);
  const date = new Intl.DateTimeFormat("ar-EG-u-nu-latn", { day: "numeric", month: "long", year: "numeric" }).format(d);
  if (!hasTime) return date;
  return `${date} — ${d.getHours().toString().padStart(2, "0")}:${d.getMinutes().toString().padStart(2, "0")}`;
}
