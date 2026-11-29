import { useThree } from "@react-three/fiber";
import { useEffect, useLayoutEffect, useMemo, useRef } from "react";
import {
  AdditiveBlending, BoxGeometry, CircleGeometry, Color, InstancedMesh, Matrix4, PlaneGeometry, Quaternion, Vector3,
} from "three";
import type { Movie } from "../../api/types";
import type { HallLayout } from "./layout";
import { fabricTexture, labelTexture, screenTexture, softDotTexture } from "./textures";
import { useDisposable } from "./useDisposable";

const floorDepth = 0.3;
/** Size in meters of one repeat of the carpet and wall textures. */
const tile = 1.6;

/** A box whose texture keeps the same scale on every face, whatever the box measures. */
function tiledBox(width: number, height: number, depth: number) {
  const geometry = new BoxGeometry(width, height, depth);
  const faces = [[depth, height], [depth, height], [width, depth], [width, depth], [width, height], [width, height]];
  const uv = geometry.attributes.uv;
  for (let i = 0; i < uv.count; i++) {
    const [u, v] = faces[Math.floor(i / 4)];
    uv.setXY(i, (uv.getX(i) * u) / tile, (uv.getY(i) * v) / tile);
  }
  return geometry;
}

function tiledPlane(width: number, height: number) {
  const geometry = new PlaneGeometry(width, height);
  const uv = geometry.attributes.uv;
  for (let i = 0; i < uv.count; i++) uv.setXY(i, (uv.getX(i) * width) / tile, (uv.getY(i) * height) / tile);
  return geometry;
}

/** A curtain: a plane folded into vertical waves. */
function foldedPlane(width: number, height: number) {
  const geometry = new PlaneGeometry(width, height, Math.max(8, Math.round(width * 24)), 1);
  const position = geometry.attributes.position;
  for (let i = 0; i < position.count; i++) position.setZ(i, Math.sin(position.getX(i) * 17) * 0.09);
  geometry.computeVertexNormals();
  return geometry;
}

function Step({ width, height, depth, z, top, map }: {
  width: number; height: number; depth: number; z: number; top: number; map: ReturnType<typeof fabricTexture>;
}) {
  const geometry = useDisposable(() => tiledBox(width, height, depth), [width, height, depth]);
  return (
    <mesh geometry={geometry} position={[0, top - height / 2, z]}>
      <meshLambertMaterial map={map} />
    </mesh>
  );
}

function Wall({ width, height, position, rotation, map }: {
  width: number; height: number; position: [number, number, number]; rotation: [number, number, number];
  map: ReturnType<typeof fabricTexture>;
}) {
  const geometry = useDisposable(() => tiledPlane(width, height), [width, height]);
  // One-sided on purpose: a camera outside the room looks straight through the near wall.
  return (
    <mesh geometry={geometry} position={position} rotation={rotation}>
      <meshLambertMaterial map={map} />
    </mesh>
  );
}

/** Small lights along the step edges, so every walkway reads at a glance. */
function StepLights({ layout }: { layout: HallLayout }) {
  const ref = useRef<InstancedMesh>(null);
  const invalidate = useThree((state) => state.invalidate);
  const count = layout.rows.length * layout.walkways.length;

  useLayoutEffect(() => {
    const mesh = ref.current;
    if (!mesh) return;
    const matrix = new Matrix4();
    let index = 0;

    for (const row of layout.rows) {
      const edge = row.z - layout.profile.rowPitch * 0.62;
      for (const walkway of layout.walkways) {
        const size = new Vector3(Math.max(0.3, walkway.width * 0.7), 0.014, 0.04);
        mesh.setMatrixAt(index++, matrix.compose(new Vector3(walkway.x, row.y + 0.008, edge + 0.04), new Quaternion(), size));
      }
    }
    mesh.instanceMatrix.needsUpdate = true;
    mesh.computeBoundingSphere();
    invalidate();
  }, [layout, invalidate]);

  return (
    <instancedMesh key={count} ref={ref} args={[undefined, undefined, count]}>
      <boxGeometry args={[1, 1, 1]} />
      <meshBasicMaterial color="#ffb45c" toneMapped={false} />
    </instancedMesh>
  );
}

function RowLabels({ layout }: { layout: HallLayout }) {
  const textures = useMemo(() => layout.rows.map((row) => labelTexture(row.label)), [layout]);
  useEffect(() => () => textures.forEach((texture) => texture.dispose()), [textures]);
  const edge = layout.seatingWidth / 2 + 0.42;

  return (
    <group>
      {layout.rows.flatMap((row, index) => [-1, 1].map((side) => (
        <sprite key={`${row.label}${side}`} position={[side * edge, row.y + 0.95, row.z]} scale={0.38}>
          <spriteMaterial map={textures[index]} />
        </sprite>
      )))}
    </group>
  );
}

function Screen({ layout, movie, caption }: { layout: HallLayout; movie: Movie; caption: string }) {
  const { width, height, bottom, z } = layout.screen;
  const invalidate = useThree((state) => state.invalidate);
  const art = useMemo(() => screenTexture(movie, caption, width / height), [movie, caption, width, height]);
  useEffect(() => {
    // The title uses a web font that may still be loading.
    let alive = true;
    document.fonts.load("700 112px Newsreader").catch(() => {}).then(() => {
      if (!alive) return;
      art.redraw();
      invalidate();
    });
    return () => {
      alive = false;
      art.texture.dispose();
    };
  }, [art, invalidate]);

  const curtainWidth = layout.roomWidth / 2 - width / 2 - 0.12;
  const curtain = useDisposable(
    () => foldedPlane(Math.max(0.2, curtainWidth), layout.roomHeight),
    [curtainWidth, layout.roomHeight],
  );

  return (
    <group>
      <mesh position={[0, bottom + height / 2, z - 0.04]}>
        <planeGeometry args={[width + 0.24, height + 0.24]} />
        <meshBasicMaterial color="#030204" />
      </mesh>
      <mesh position={[0, bottom + height / 2, z]}>
        <planeGeometry args={[width, height]} />
        <meshBasicMaterial map={art.texture} toneMapped={false} />
      </mesh>

      {curtainWidth > 0.2 && [-1, 1].map((side) => (
        <mesh
          key={side}
          geometry={curtain}
          position={[side * (width / 2 + 0.12 + curtainWidth / 2), layout.roomHeight / 2, z - 0.2]}
        >
          <meshLambertMaterial color="#6d1420" />
        </mesh>
      ))}
    </group>
  );
}

function WallLamps({ layout }: { layout: HallLayout }) {
  const glow = useDisposable(() => softDotTexture("255 176 92"), []);
  const spacing = Math.max(1, Math.round(2.8 / layout.profile.rowPitch));
  const lamps = layout.rows.filter((_, index) => index % spacing === 0);

  return (
    <group>
      {lamps.flatMap((row) => [-1, 1].map((side) => (
        <group
          key={`${row.label}${side}`}
          position={[side * (layout.roomWidth / 2 - 0.02), row.y + 2.15, row.z]}
          rotation={[0, (-side * Math.PI) / 2, 0]}
        >
          <mesh>
            <planeGeometry args={[1.5, 2.3]} />
            <meshBasicMaterial map={glow} transparent opacity={0.5} blending={AdditiveBlending} depthWrite={false} />
          </mesh>
          <mesh position={[0, 0, 0.01]}>
            <planeGeometry args={[0.09, 0.46]} />
            <meshBasicMaterial color="#ffd9a6" toneMapped={false} />
          </mesh>
        </group>
      )))}
    </group>
  );
}

/** Pinpoint lights on the ceiling, visible when looking up from a seat. */
function CeilingLights({ layout }: { layout: HallLayout }) {
  const ref = useRef<InstancedMesh>(null);
  const invalidate = useThree((state) => state.invalidate);
  const length = layout.zBack - layout.zFront;
  const columns = Math.floor(layout.roomWidth / 1.7);
  const rows = Math.floor(length / 1.9);
  const dot = useDisposable(() => new CircleGeometry(0.028, 8).rotateX(Math.PI / 2), []);

  useLayoutEffect(() => {
    const mesh = ref.current;
    if (!mesh) return;
    const matrix = new Matrix4();

    for (let index = 0; index < columns * rows; index++) {
      mesh.setMatrixAt(index, matrix.makeTranslation(
        (((index % columns) + 0.5) / columns - 0.5) * layout.roomWidth,
        layout.roomHeight - 0.01,
        layout.zFront + ((Math.floor(index / columns) + 0.5) / rows) * length,
      ));
    }
    mesh.instanceMatrix.needsUpdate = true;
    mesh.computeBoundingSphere();
    invalidate();
  }, [layout, columns, rows, length, invalidate]);

  return (
    <instancedMesh key={columns * rows} ref={ref} args={[dot, undefined, columns * rows]}>
      <meshBasicMaterial color="#cbd6ff" toneMapped={false} />
    </instancedMesh>
  );
}

export function Room({ layout, movie, caption, detailed, seated }: {
  layout: HallLayout; movie: Movie; caption: string; detailed: boolean;
  /** Row letters guide the overview; from inside a seat they would only get in the way. */
  seated: boolean;
}) {
  const carpet = useDisposable(() => fabricTexture("#3a1c2a"), []);
  const panel = useDisposable(() => fabricTexture("#2a2238", true), []);
  const ceiling = useDisposable(() => fabricTexture("#0e0b14"), []);

  const { roomWidth, roomHeight, zFront, zBack, screen, rows, profile } = layout;
  const length = zBack - zFront;
  const middle = (zFront + zBack) / 2;
  const wallHeight = roomHeight + floorDepth;
  const wallY = roomHeight - wallHeight / 2;
  const frontEdge = -profile.rowPitch * 0.62;

  const screenLight = useMemo(
    () => new Color(movie.secondaryColor).lerp(new Color("#ffffff"), 0.45),
    [movie.secondaryColor],
  );

  return (
    <group>
      <Step width={roomWidth} height={floorDepth} depth={frontEdge - zFront} z={(zFront + frontEdge) / 2} top={0} map={carpet} />
      {rows.map((row, index) => {
        const start = row.z - profile.rowPitch * 0.62;
        const end = index === rows.length - 1 ? zBack : start + profile.rowPitch;
        return (
          <Step
            key={row.label} width={roomWidth} height={row.y + floorDepth} depth={end - start}
            z={(start + end) / 2} top={row.y} map={carpet}
          />
        );
      })}

      <Wall width={length} height={wallHeight} position={[-roomWidth / 2, wallY, middle]} rotation={[0, Math.PI / 2, 0]} map={panel} />
      <Wall width={length} height={wallHeight} position={[roomWidth / 2, wallY, middle]} rotation={[0, -Math.PI / 2, 0]} map={panel} />
      <Wall width={roomWidth} height={wallHeight} position={[0, wallY, zBack]} rotation={[0, Math.PI, 0]} map={panel} />
      <Wall width={roomWidth} height={wallHeight} position={[0, wallY, zFront]} rotation={[0, 0, 0]} map={ceiling} />
      <Wall width={roomWidth} height={length} position={[0, roomHeight, middle]} rotation={[Math.PI / 2, 0, 0]} map={ceiling} />

      {/* Projection window. */}
      <mesh position={[0, roomHeight - 0.75, zBack - 0.01]} rotation={[0, Math.PI, 0]}>
        <planeGeometry args={[0.7, 0.28]} />
        <meshBasicMaterial color="#dbe8ff" toneMapped={false} />
      </mesh>

      <Screen layout={layout} movie={movie} caption={caption} />
      <StepLights layout={layout} />
      {!seated && <RowLabels layout={layout} />}
      <WallLamps layout={layout} />

      {/* The screen lights the front of the hall in the movie's color. */}
      <pointLight position={[0, screen.bottom + 0.8, screen.z + 1.4]} intensity={detailed ? 45 : 25} color={screenLight} />
      <directionalLight position={[-2, 4, zFront]} intensity={0.9} color={screenLight} />

      {detailed && <CeilingLights layout={layout} />}
      <hemisphereLight args={["#d2c8f4", "#46292f", detailed ? 2.1 : 2.3]} />
      <directionalLight position={[4, roomHeight + 6, zBack + 4]} intensity={detailed ? 2.4 : 2} color="#ffe6cc" />
    </group>
  );
}
