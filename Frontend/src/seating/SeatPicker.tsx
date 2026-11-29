import { Component, lazy, Suspense, useState, type ReactNode } from "react";
import type { Movie } from "../api/types";
import { Loading } from "../components/Status";
import { Icon } from "../components/Icon";
import { SeatMap2D } from "./SeatMap2D";
import type { SeatPickerProps } from "./types";

// The 3D hall brings a large library with it, so it is downloaded only when asked for.
const load3D = () => lazy(() => import("./three/SeatMap3D").then((module) => ({ default: module.SeatMap3D })));

type View = "2d" | "3d";
const storageKey = "perde.seatView";

const supportsWebGL = (() => {
  try {
    return Boolean(document.createElement("canvas").getContext("webgl2"));
  } catch {
    return false;
  }
})();

function readView(): View {
  try {
    return supportsWebGL && localStorage.getItem(storageKey) === "3d" ? "3d" : "2d";
  } catch {
    return "2d";
  }
}

/** Lets the visitor choose between the 2D plan and the 3D hall; both share one selection. */
export function SeatPicker({ movie, ...props }: SeatPickerProps & { movie: Movie }) {
  const [view, setView] = useState<View>(readView);
  // A failed download stays failed inside one lazy component, so retrying needs a new one.
  const [SeatMap3D, setSeatMap3D] = useState(load3D);

  function choose(next: View) {
    setView(next);
    try {
      localStorage.setItem(storageKey, next);
    } catch {
      // Storage is optional.
    }
  }

  function leaveBroken3D() {
    setSeatMap3D(load3D);
    choose("2d");
  }

  return (
    <>
      {supportsWebGL && (
        <div className="viewswitch" role="group" aria-label="Salon görünümü">
          <button type="button" aria-pressed={view === "2d"} onClick={() => choose("2d")}><Icon name="grid" />2D oturma düzeni</button>
          <button type="button" aria-pressed={view === "3d"} onClick={() => choose("3d")}><Icon name="cube" />3D salon önizleme</button>
        </div>
      )}

      {view === "3d" ? (
        <Fallback onBack={leaveBroken3D}>
          <Suspense fallback={<Loading label="3D salon indiriliyor…" />}>
            <SeatMap3D movie={movie} {...props} />
          </Suspense>
        </Fallback>
      ) : (
        <SeatMap2D {...props} />
      )}
    </>
  );
}

class Fallback extends Component<{ onBack: () => void; children: ReactNode }, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  render() {
    if (!this.state.failed) return this.props.children;

    return (
      <div className="state" role="alert">
        <h2>3D salon açılamadı</h2>
        <p className="muted">Koltuğunuzu 2D plandan seçebilirsiniz.</p>
        <button type="button" className="button" onClick={this.props.onBack}>2D plana dön</button>
      </div>
    );
  }
}
