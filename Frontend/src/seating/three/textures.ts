import { CanvasTexture, RepeatWrapping, SRGBColorSpace } from "three";
import type { Movie } from "../../api/types";

// Every texture is drawn on a canvas, so the 3D hall needs no image files.

function canvas(width: number, height: number) {
  const element = document.createElement("canvas");
  element.width = width;
  element.height = height;
  return { element, context: element.getContext("2d")! };
}

function toTexture(element: HTMLCanvasElement) {
  const texture = new CanvasTexture(element);
  texture.colorSpace = SRGBColorSpace;
  texture.anisotropy = 8;
  return texture;
}

/** Speckled fabric used for the carpet and the acoustic wall panels. */
export function fabricTexture(base: string, stripes = false) {
  const { element, context } = canvas(256, 256);
  context.fillStyle = base;
  context.fillRect(0, 0, 256, 256);

  // A fixed sequence keeps the pattern identical on every visit.
  let seed = 7;
  const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

  for (let i = 0; i < 5000; i++) {
    context.fillStyle = random() > 0.5 ? "rgb(255 255 255 / 0.05)" : "rgb(0 0 0 / 0.14)";
    context.fillRect(random() * 256, random() * 256, 2, 2);
  }

  if (stripes) {
    context.fillStyle = "rgb(0 0 0 / 0.35)";
    for (let x = 0; x < 256; x += 64) context.fillRect(x, 0, 7, 256);
  }

  const texture = toTexture(element);
  texture.wrapS = texture.wrapT = RepeatWrapping;
  return texture;
}

function wrap(context: CanvasRenderingContext2D, text: string, maxWidth: number) {
  const lines: string[] = [];
  for (const word of text.split(" ")) {
    const joined = lines.length ? `${lines[lines.length - 1]} ${word}` : word;
    if (lines.length && context.measureText(joined).width <= maxWidth) lines[lines.length - 1] = joined;
    else lines.push(word);
  }
  return lines;
}

/** The picture on the screen, built from the movie's two colors. */
export function screenTexture(movie: Movie, caption: string, ratio: number) {
  const width = 1600;
  const height = Math.round(width / ratio);
  const { element, context } = canvas(width, height);
  const texture = toTexture(element);

  const draw = () => {
    const sky = context.createLinearGradient(0, 0, 0, height);
    sky.addColorStop(0, movie.primaryColor);
    sky.addColorStop(1, "#07060a");
    context.fillStyle = sky;
    context.fillRect(0, 0, width, height);

    const glow = context.createRadialGradient(width * 0.68, height * 0.34, 0, width * 0.68, height * 0.34, width * 0.42);
    glow.addColorStop(0, movie.secondaryColor);
    glow.addColorStop(1, "rgb(0 0 0 / 0)");
    context.globalAlpha = 0.7;
    context.fillStyle = glow;
    context.fillRect(0, 0, width, height);

    context.strokeStyle = movie.secondaryColor;
    context.lineWidth = 3;
    for (let ring = 1; ring <= 5; ring++) {
      context.globalAlpha = 0.55 - ring * 0.08;
      context.beginPath();
      context.ellipse(width * 0.68, height * 0.36, ring * 90, ring * 34, -0.35, 0, Math.PI * 2);
      context.stroke();
    }

    context.globalAlpha = 1;
    context.fillStyle = "#ffffff";
    context.textAlign = "center";
    context.shadowColor = "rgb(0 0 0 / 0.65)";
    context.shadowBlur = 24;
    context.font = "700 112px Newsreader, Georgia, serif";
    const lines = wrap(context, movie.title, width * 0.82);
    const top = height * 0.68 - (lines.length - 1) * 62;
    lines.forEach((line, index) => context.fillText(line, width / 2, top + index * 124));

    context.font = "500 38px 'DM Sans', system-ui, sans-serif";
    context.fillStyle = "rgb(255 255 255 / 0.75)";
    context.fillText(caption, width / 2, height * 0.9);
    context.shadowBlur = 0;
    texture.needsUpdate = true;
  };

  draw();
  return { texture, redraw: draw };
}

export function labelTexture(text: string) {
  const { element, context } = canvas(128, 128);
  context.fillStyle = "rgb(12 10 16 / 0.82)";
  context.beginPath();
  context.arc(64, 64, 58, 0, Math.PI * 2);
  context.fill();
  context.strokeStyle = "#f4b860";
  context.lineWidth = 5;
  context.stroke();
  context.fillStyle = "#ffe7c2";
  context.font = "700 68px 'DM Sans', system-ui, sans-serif";
  context.textAlign = "center";
  context.textBaseline = "middle";
  context.fillText(text, 64, 69);
  return toTexture(element);
}

/** A soft round gradient, used for contact shadows and the glow around wall lamps. */
export function softDotTexture(color: string) {
  const { element, context } = canvas(128, 128);
  const gradient = context.createRadialGradient(64, 64, 0, 64, 64, 64);
  gradient.addColorStop(0, `rgb(${color} / 0.85)`);
  gradient.addColorStop(0.55, `rgb(${color} / 0.35)`);
  gradient.addColorStop(1, `rgb(${color} / 0)`);
  context.fillStyle = gradient;
  context.fillRect(0, 0, 128, 128);
  return toTexture(element);
}
