/** "high" is meant for computers, "low" for phones, tablets and weak machines. */
export type Quality = "high" | "low";

const storageKey = "perde.3d.quality";

function detect(): Quality {
  const touchFirst = window.matchMedia("(pointer: coarse)").matches;
  const narrow = window.innerWidth < 760;
  const fewCores = (navigator.hardwareConcurrency || 8) <= 4;
  return touchFirst || narrow || fewCores ? "low" : "high";
}

/** The visitor's own choice wins over detection. */
export function readQuality(): Quality {
  try {
    const stored = localStorage.getItem(storageKey);
    if (stored === "high" || stored === "low") return stored;
  } catch {
    // Storage is optional.
  }
  return detect();
}

export function saveQuality(quality: Quality) {
  try {
    localStorage.setItem(storageKey, quality);
  } catch {
    // Storage is optional.
  }
}
