/** The mark of the site: a seal, as on a stamped document. */
export function BrandMark({ className = "size-9", light = false }: { className?: string; light?: boolean }) {
  const [seal, line] = light ? ["fill-white", "stroke-brand-deep"] : ["fill-brand", "stroke-white"];
  return (
    <svg viewBox="0 0 40 40" aria-hidden="true" className={className}>
      <path d={SEAL} className={seal} />
      <circle cx="20" cy="20" r="12.5" className={`fill-none ${line}`} strokeWidth="1.2" />
      <path d="M14.5 20.5l3.8 3.8 7.4-8" className={`fill-none ${line}`} strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

// 24 points around the middle, every second one a little further out: the edge of a seal.
const SEAL = Array.from({ length: 24 }, (_, i) => {
  const angle = (i / 24) * 2 * Math.PI;
  const radius = i % 2 === 0 ? 19.5 : 17.2;
  return `${i === 0 ? "M" : "L"}${(20 + radius * Math.sin(angle)).toFixed(2)} ${(20 - radius * Math.cos(angle)).toFixed(2)}`;
}).join("") + "Z";
