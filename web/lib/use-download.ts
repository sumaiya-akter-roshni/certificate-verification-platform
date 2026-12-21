import { useRef, useState } from "react";
import { saveFile } from "./save-file";
import type { Result } from "./staff-api";

/**
 * Fetches a file that needs the access token and gives it to the browser's download list, or keeps the API's message.
 * One file at a time: a second click while one is on its way does nothing.
 */
export function useDownload() {
  const [error, setError] = useState("");
  const [isBusy, setIsBusy] = useState(false);
  const isRunning = useRef(false);

  const download = async (file: () => Promise<Result<Blob>>, name: string) => {
    if (isRunning.current) {
      return;
    }
    isRunning.current = true;
    setIsBusy(true);
    setError("");
    try {
      const result = await file();
      if (result.ok) {
        saveFile(result.value, name);
      } else {
        setError(result.problem.message);
      }
    } catch {
      setError("The file could not be saved. Please try again.");
    } finally {
      isRunning.current = false;
      setIsBusy(false);
    }
  };

  return { download, error, isBusy };
}
