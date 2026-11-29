import { useLoader, useThree, type ThreeEvent } from "@react-three/fiber";
import { useEffect, useLayoutEffect, useRef } from "react";
import {
  Color, InstancedMesh, Matrix4, MeshLambertMaterial, MeshStandardMaterial, PlaneGeometry, Quaternion, Vector3,
  type BufferGeometry, type Mesh,
} from "three";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import type { TakenStatus } from "../../api/types";
import type { HallLayout, SeatPlacement } from "./layout";
import seatHighUrl from "./models/seat-high.glb?url";
import seatLowUrl from "./models/seat-low.glb?url";
import { colorOf, seatColors } from "./palette";
import { softDotTexture } from "./textures";
import { useDisposable } from "./useDisposable";

/** A pointer that travelled further than this was turning the hall, not picking a seat. */
const clickSlopPx = 8;

const white = new Color("#ffffff");

function place(mesh: InstancedMesh | null, items: SeatPlacement[], offset: [number, number, number], scale: [number, number, number]) {
  if (!mesh) return;
  const matrix = new Matrix4();
  const rotation = new Quaternion();
  const size = new Vector3(...scale);

  items.forEach((item, index) => {
    const position = new Vector3(item.x + offset[0], item.y + offset[1], item.z + offset[2]);
    mesh.setMatrixAt(index, matrix.compose(position, rotation, size));
  });

  mesh.instanceMatrix.needsUpdate = true;
  // Pointer picking starts with this sphere, so it has to cover every instance.
  mesh.computeBoundingSphere();
}

interface Props {
  layout: HallLayout;
  detailed: boolean;
  taken: ReadonlyMap<string, TakenStatus>;
  selected: ReadonlySet<string>;
  hoveredId: string | null;
  focusedId: string | null;
  onHover: (place: SeatPlacement | null) => void;
  onPick: (place: SeatPlacement) => void;
  onReady: () => void;
}

/** Draws every seat with one instanced mesh per material and recolors only the upholstery. */
export function Seats({ layout, detailed, taken, selected, hoveredId, focusedId, onHover, onPick, onReady }: Props) {
  const model = useLoader(GLTFLoader, detailed ? seatHighUrl : seatLowUrl);
  const geometryOf = (name: string) => (model.scene.getObjectByName(name) as Mesh | undefined)?.geometry;
  const invalidate = useThree((state) => state.invalidate);
  const element = useThree((state) => state.gl.domElement);

  const items = layout.seats;
  const scale = layout.profile.seatScale;

  const fabric = useDisposable(
    () => detailed
      ? new MeshStandardMaterial({ vertexColors: true, roughness: 0.82 })
      : new MeshLambertMaterial({ vertexColors: true }),
    [detailed],
  );
  const shell = useDisposable(
    () => detailed
      ? new MeshStandardMaterial({ color: "#24202c", vertexColors: true, roughness: 0.42, metalness: 0.15 })
      : new MeshLambertMaterial({ color: "#24202c", vertexColors: true }),
    [detailed],
  );
  const metal = useDisposable(
    () => new MeshStandardMaterial({ color: "#e0b268", vertexColors: true, roughness: 0.35, metalness: 0.55 }),
    [],
  );
  const shadow = useDisposable(() => softDotTexture("0 0 0"), []);
  const shadowQuad = useDisposable(() => new PlaneGeometry(1, 1).rotateX(-Math.PI / 2), []);

  const fabricMesh = useRef<InstancedMesh>(null);
  const shellMesh = useRef<InstancedMesh>(null);
  const metalMesh = useRef<InstancedMesh>(null);
  const shadowMesh = useRef<InstancedMesh>(null);
  const hitMesh = useRef<InstancedMesh>(null);

  useLayoutEffect(() => {
    for (const mesh of [fabricMesh, shellMesh, metalMesh]) place(mesh.current, items, [0, 0, 0], scale);
    place(shadowMesh.current, items, [0, 0.006, 0.02], [layout.profile.seatPitch * 1.15, 1, 0.95]);
    place(hitMesh.current, items, [0, 0.54, 0.05], [0.58 * scale[0], 1.05, 0.66 * scale[2]]);
    invalidate();
  }, [items, scale, detailed, layout, invalidate]);

  useLayoutEffect(() => {
    const mesh = fabricMesh.current;
    if (!mesh) return;

    const color = new Color();
    items.forEach(({ seat }, index) => {
      color.set(colorOf(seat, taken.get(seat.ticketId), selected.has(seat.ticketId)));
      if (seat.ticketId === hoveredId) color.lerp(white, 0.32);
      mesh.setColorAt(index, color);
    });
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
    invalidate();
  }, [items, taken, selected, hoveredId, detailed, invalidate]);

  useEffect(() => {
    element.style.cursor = hoveredId ? "pointer" : "grab";
  }, [element, hoveredId]);

  useEffect(onReady, []);

  const pick = (event: ThreeEvent<MouseEvent>) => {
    event.stopPropagation();
    if (event.delta > clickSlopPx || event.instanceId === undefined) return;
    onPick(items[event.instanceId]);
  };

  const hover = (event: ThreeEvent<PointerEvent>) => {
    event.stopPropagation();
    if (event.pointerType !== "mouse" || event.instanceId === undefined) return;
    const item = items[event.instanceId];
    onHover(item.seat.ticketId === focusedId ? null : item);
  };

  const part = (name: string, material: MeshStandardMaterial | MeshLambertMaterial, ref: typeof fabricMesh) => {
    const geometry: BufferGeometry | undefined = geometryOf(name);
    return geometry && (
      <instancedMesh key={`${name}-${detailed}-${items.length}`} ref={ref} args={[geometry, material, items.length]} />
    );
  };

  return (
    <group>
      {part("Fabric", fabric, fabricMesh)}
      {part("Shell", shell, shellMesh)}
      {part("Metal", metal, metalMesh)}

      {detailed && (
        <instancedMesh key={`shadow-${items.length}`} ref={shadowMesh} args={[shadowQuad, undefined, items.length]}>
          <meshBasicMaterial map={shadow} transparent depthWrite={false} />
        </instancedMesh>
      )}

      {/* Picking against simple boxes is far cheaper than against every seat triangle. */}
      <instancedMesh
        key={`hit-${items.length}`}
        ref={hitMesh}
        args={[undefined, undefined, items.length]}
        onClick={pick}
        onPointerMove={hover}
        onPointerOut={() => onHover(null)}
      >
        <boxGeometry args={[1, 1, 1]} />
        <meshBasicMaterial visible={false} />
      </instancedMesh>

      {items.filter(({ seat }) => selected.has(seat.ticketId)).map((item) => (
        <mesh
          key={item.seat.ticketId}
          position={[item.x, item.y + 1.42, item.z + 0.3 * scale[2]]}
          rotation={[Math.PI, 0, 0]}
        >
          <coneGeometry args={[0.12, 0.24, 4]} />
          <meshBasicMaterial color={seatColors.selected} toneMapped={false} />
        </mesh>
      ))}
    </group>
  );
}
