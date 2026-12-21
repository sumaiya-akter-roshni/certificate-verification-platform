import { useState } from "react";
import { saveFile } from "./save-file";
import type { Result } from "./staff-api";

/** Fetches a file that needs the access token and gives it to the browser's download list, or keeps the API's message. */
export function useDownload() {
  const [error, setError] = useState("");
  const [isBusy, setIsBusy] = useState(false);

  const download = async (file: () => Promise<Result<Blob>>, name: string) => {
    setIsBusy(true);
    setError("");
    const result = await file();
    setIsBusy(false);
    if (result.ok) {
      saveFile(result.value, name);
    } else {
      setError(result.problem.message);
    }
  };

  return { download, error, isBusy };
}
