import jsQR from "jsqr";

/**
 * Finds a QR code in a photo or a camera frame. The browser's own reader (BarcodeDetector) where there is one,
 * otherwise jsQR: Safari and Firefox have none. jsQR is part of the scan page, so it also works without internet.
 */
interface Detector {
  detect(source: ImageBitmap | HTMLVideoElement): Promise<{ rawValue: string }[]>;
}

interface DetectorClass {
  new (options: { formats: string[] }): Detector;
  getSupportedFormats(): Promise<string[]>;
}

let native: Promise<Detector | null> | undefined;

function nativeReader() {
  native ??= (async () => {
    const Reader = (globalThis as { BarcodeDetector?: DetectorClass }).BarcodeDetector;
    try {
      return Reader && (await Reader.getSupportedFormats()).includes("qr_code") ? new Reader({ formats: ["qr_code"] }) : null;
    } catch {
      return null;
    }
  })();
  return native;
}

const LARGEST_SIDE = 1280; // enough for a QR that fills part of a phone photo, and fast

/** The text of a QR in the picture, or undefined. `thorough`: for a photo, also try jsQR when the browser finds none. */
export async function readQr(source: ImageBitmap | HTMLVideoElement, thorough: boolean): Promise<string | undefined> {
  const reader = await nativeReader();
  if (reader) {
    try {
      const [code] = await reader.detect(source);
      if (code?.rawValue || !thorough) {
        return code?.rawValue || undefined;
      }
    } catch {
      // Some browsers have the reader but fail on some pictures: jsQR tries.
    }
  }
  return readWithJsQr(source);
}

function readWithJsQr(source: ImageBitmap | HTMLVideoElement) {
  const [width, height] = source instanceof HTMLVideoElement ? [source.videoWidth, source.videoHeight] : [source.width, source.height];
  if (!width || !height) {
    return undefined;
  }
  const scale = Math.min(1, LARGEST_SIDE / Math.max(width, height));
  const canvas = document.createElement("canvas");
  canvas.width = Math.round(width * scale);
  canvas.height = Math.round(height * scale);
  const context = canvas.getContext("2d", { willReadFrequently: true });
  if (!context) {
    return undefined;
  }
  context.drawImage(source, 0, 0, canvas.width, canvas.height);
  const { data } = context.getImageData(0, 0, canvas.width, canvas.height);
  return jsQR(data, canvas.width, canvas.height)?.data || undefined;
}
