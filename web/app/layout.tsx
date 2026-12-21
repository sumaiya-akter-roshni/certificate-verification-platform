import type { Metadata } from "next";
import type { ReactNode } from "react";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Certificate Verification · Dhaka Education Board", template: "%s · Dhaka Education Board" },
  description: "Check if an SSC or HSC certificate of Dhaka Education Board is genuine. Free, no login.",
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="en">
      <body className="flex min-h-screen flex-col bg-white text-slate-900">
        <noscript>
          <p className="border-b border-amber-400 bg-amber-50 p-4">This site needs JavaScript. Please turn it on.</p>
        </noscript>
        {children}
      </body>
    </html>
  );
}
