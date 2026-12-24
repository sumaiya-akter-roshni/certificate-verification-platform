import type { ReactNode } from "react";

/** A pale box where a button, a picture or a badge will stand. Sizes are classes: the site's security policy allows no style attributes. */
export const Bone = ({ className }: { className: string }) => <span className={`bone ${className}`} />;

/**
 * A pale bar where a line of text will stand. It takes the height of that line (24 px, or a height class), so nothing moves
 * later. A long one is "w-full max-w-96": a fixed width can make a phone's page wider than its screen.
 */
export const Line = ({ className }: { className: string }) => <span className={`bone-line ${className}`} />;

/** A button: filled like the main button of a page, or only an outline like the others. */
export const ButtonSkeleton = ({ className, isOutline = false }: { className: string; isOutline?: boolean }) => (
  <span className={`h-11 rounded-lg ${isOutline ? "block border border-line bg-white" : "bone"} ${className}`} />
);

/** A field of a form with its label. */
export const FieldSkeleton = () => (
  <div>
    <Line className="w-28" />
    <span className="field border-line" />
  </div>
);

/** The shape of what is still loading. It is only for the eye: a text beside it says that the page is loading. */
export const Skeleton = ({ children, className = "" }: { children: ReactNode; className?: string }) => (
  <div aria-hidden="true" className={`skeleton ${className}`}>{children}</div>
);

/** Draws the same thing a few times. */
export const times = (count: number, draw: (index: number) => ReactNode) => Array.from({ length: count }, (_, index) => draw(index));
