import { redirect } from "next/navigation";

/** Until the landing page (T2) is here, the first page is the verify form. */
export default function HomePage() {
  redirect("/verify");
}
