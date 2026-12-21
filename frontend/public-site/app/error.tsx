"use client";

/** Shown when a page fails, for example when the API does not answer. The code finds the error in the server log. */
export default function ErrorPage({ error }: { error: Error & { digest?: string } }) {
  return (
    <>
      <title>Something went wrong</title>
      <h1 className="text-2xl font-semibold">Something went wrong</h1>
      <p className="mt-2">The page could not be shown. Please try again in a minute.</p>
      {error.digest && (
        <p className="mt-2 text-muted">
          If it keeps happening, tell the support team this code: <code>{error.digest}</code>
        </p>
      )}
      <a href="/verify" className="button-outline mt-4">Back to verify</a>
    </>
  );
}
