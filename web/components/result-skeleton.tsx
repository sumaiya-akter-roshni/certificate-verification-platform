import { useIsSlow, WAKING_UP } from "@/lib/use-is-slow";
import { Bone, ButtonSkeleton, Line } from "./skeleton";

/** The usual widths of the values of a result, from its number to its date. The full one is the institute: two lines on a phone. */
const VALUES = ["w-44", "w-36", "w-52", "w-full max-w-64", "w-12", "w-28"];

/**
 * The place of a result while it is checked; `text` says what is checked. It has none of the four colours, because each
 * of them says a result.
 */
export function ResultSkeleton({ text }: { text: string }) {
  const isSlow = useIsSlow(true);
  return (
    <div className="skeleton rounded-xl border border-line bg-white">
      <div className="flex gap-4 border-b-2 border-line px-6 py-6 sm:px-8">
        <Bone className="size-12 shrink-0 rounded-full" />
        {/* As high as the name of a result with its sentence: four lines on a phone, two on a computer. */}
        <div className="min-h-38 min-w-0 flex-1 sm:min-h-25">
          <p className="display text-2xl sm:leading-[2.8rem]">{text}</p>
          {isSlow ? (
            <p className="mt-1 text-[17px] text-muted">{WAKING_UP}</p>
          ) : (
            <div className="mt-1"><Line className="w-full" /><Line className="w-full sm:hidden" /><Line className="w-1/3" /></div>
          )}
        </div>
      </div>
      <div className="px-6 py-2 sm:px-8">
        {VALUES.map((width) => (
          <div key={width} className="grid gap-x-6 gap-y-0.5 border-t border-line py-3 first:border-t-0 sm:grid-cols-[11rem_1fr] sm:items-center">
            <Line className="h-5 w-24" />
            <Line className={`h-7 ${width}`} />
            {width.startsWith("w-full") && <Line className="h-6.5 w-1/3 sm:hidden" />}
          </div>
        ))}
      </div>
      <div className="border-t border-line bg-paper px-6 py-4 sm:px-8">
        <Line className="h-5 w-full max-w-96" />
        <Line className="h-5 w-24 sm:hidden" />
      </div>
      <div className="flex flex-wrap gap-3 border-t border-line px-6 py-4 sm:px-8">
        <ButtonSkeleton className="w-45" />
        <ButtonSkeleton className="w-31" isOutline />
      </div>
    </div>
  );
}
