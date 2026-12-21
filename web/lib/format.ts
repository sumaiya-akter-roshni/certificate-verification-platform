const time = new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit", timeZone: "Asia/Dhaka" });
const day = new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });

/** Always the time in Dhaka, also on a computer with another time zone. */
export const dhakaTime = (at?: string) => (at ? time.format(new Date(at)) : "");

/** A date without a time, for example a date of birth ("2008-05-14"). */
export const formatDate = (date: string) => day.format(new Date(date));

/** Today in Dhaka, for example "2026-12-22". */
export const dhakaToday = () => new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Dhaka" }).format(new Date());

export const formatNumber = (value: number) => value.toLocaleString("en-US");
