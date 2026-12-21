const DAY = { day: "numeric", month: "short", year: "numeric" } as const;
const day = new Intl.DateTimeFormat("en-GB", { ...DAY, timeZone: "UTC" });
const dhakaDay = new Intl.DateTimeFormat("en-GB", { ...DAY, timeZone: "Asia/Dhaka" });
const dhakaClock = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit", timeZone: "Asia/Dhaka" });

/** Always the time in Dhaka, also on a computer with another time zone. Day and time apart, because Safari puts "at" between them. */
export const dhakaTime = (at?: string) => (at ? `${dhakaDay.format(new Date(at))}, ${dhakaClock.format(new Date(at))}` : "");

/** A date without a time, for example a date of birth ("2008-05-14"). */
export const formatDate = (date: string) => day.format(new Date(date));

/** Today in Dhaka, for example "2026-12-22". */
export const dhakaToday = () => new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Dhaka" }).format(new Date());

export const formatNumber = (value: number) => value.toLocaleString("en-US");
