import { useFrame, useThree } from "@react-three/fiber";
import { useEffect, useRef } from "react";
import { MathUtils, Vector3, type PerspectiveCamera } from "three";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
import { eyeOf, type HallLayout, type SeatPlacement } from "./layout";

interface Pose {
  position: Vector3;
  target: Vector3;
  fov: number;
}

const overviewFov = 46;
const flightMs = 950;

/** The closest viewpoint behind the hall that still shows every seat and the screen. */
function overviewPose(layout: HallLayout, aspect: number): Pose {
  const { seatingWidth, rows, screen, zFront } = layout;
  const back = rows[rows.length - 1];

  // Upright screens (phones) look down more steeply and frame the seats tightly, because
  // there the width is what limits how large a seat appears.
  const upright = MathUtils.clamp((1.2 - aspect) / 0.5, 0, 1);
  const half = seatingWidth / 2 + MathUtils.lerp(0.6, 0.45, upright);
  const screenHalf = MathUtils.lerp(screen.width / 2, Math.min(screen.width / 2, half * 0.75), upright);
  const elevation = MathUtils.degToRad(MathUtils.lerp(41, 58, upright));

  const corners = [-1, 1].flatMap((side) => [
    new Vector3(side * half, 0, -0.5),
    new Vector3(side * half, back.y + 1, back.z + 0.5),
    new Vector3(side * screenHalf, screen.bottom, screen.z),
    new Vector3(side * screenHalf, screen.bottom + screen.height, screen.z),
  ]);

  const target = new Vector3(0, back.y * 0.4 + 0.6, (back.z + zFront) * 0.42);
  const outward = new Vector3(0, Math.sin(elevation), Math.cos(elevation));
  const right = new Vector3(1, 0, 0);
  const up = new Vector3().crossVectors(outward, right);
  const tanY = Math.tan(MathUtils.degToRad(overviewFov) / 2);
  const tanX = tanY * aspect;

  const fit = () => Math.max(...corners.map((corner) => {
    const offset = corner.clone().sub(target);
    const nearer = offset.dot(outward);
    return nearer + Math.max(Math.abs(offset.dot(right)) / tanX, Math.abs(offset.dot(up)) / tanY);
  })) * 1.02;

  // Fit, center the picture vertically, then fit again from the new target.
  let distance = fit();
  for (let pass = 0; pass < 3; pass++) {
    const heights = corners.map((corner) => {
      const offset = corner.clone().sub(target);
      return offset.dot(up) / (distance - offset.dot(outward));
    });
    target.addScaledVector(up, ((Math.max(...heights) + Math.min(...heights)) / 2) * distance);
    distance = fit();
  }

  return { position: target.clone().addScaledVector(outward, distance), target, fov: overviewFov };
}

/** A natural field of view, widened on narrow screens so the surroundings stay visible. */
function seatFov(aspect: number) {
  const minimumHorizontal = MathUtils.degToRad(78);
  const needed = MathUtils.radToDeg(2 * Math.atan(Math.tan(minimumHorizontal / 2) / aspect));
  return MathUtils.clamp(needed, 58, 88);
}

const direction = (yaw: number, pitch: number) =>
  new Vector3(Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), -Math.cos(yaw) * Math.cos(pitch));

const ease = (t: number) => (t < 0.5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2);

interface Props {
  layout: HallLayout;
  focus: SeatPlacement | null;
  /** Changes when the visitor asks for the starting view again. */
  resetToken: number;
}

export function CameraRig({ layout, focus, resetToken }: Props) {
  const camera = useThree((state) => state.camera) as PerspectiveCamera;
  const element = useThree((state) => state.gl.domElement);
  const invalidate = useThree((state) => state.invalidate);
  const aspect = useThree((state) => state.size.width / state.size.height);
  const height = useThree((state) => state.size.height);

  const controls = useRef<OrbitControls | null>(null);
  const flight = useRef<{ from: Pose; to: Pose; start: number; duration: number; orbit: boolean } | null>(null);
  /** Where the overview camera was before moving into a seat. */
  const saved = useRef<Pose | null>(null);
  const seated = useRef<{ eye: Vector3; yaw: number; pitch: number; centerYaw: number } | null>(null);
  const lookingAt = useRef(new Vector3());
  /** True once the visitor moved the overview; resizing then leaves their view alone. */
  const moved = useRef(false);
  const placed = useRef(false);

  const current = (): Pose => ({
    position: camera.position.clone(),
    target: (seated.current || flight.current ? lookingAt.current : controls.current!.target).clone(),
    fov: camera.fov,
  });

  const apply = (pose: Pose) => {
    camera.position.copy(pose.position);
    camera.fov = pose.fov;
    camera.lookAt(pose.target);
    camera.updateProjectionMatrix();
    lookingAt.current.copy(pose.target);
  };

  const land = (to: Pose, orbit: boolean) => {
    apply(to);
    const orbitControls = controls.current!;
    if (orbit) {
      orbitControls.target.copy(to.target);
      orbitControls.enabled = true;
      orbitControls.update();
    }
    invalidate();
  };

  const flyTo = (to: Pose, orbit: boolean) => {
    const from = current();
    controls.current!.enabled = false;
    const still = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (still) {
      flight.current = null;
      land(to, orbit);
      return;
    }
    lookingAt.current.copy(from.target);
    flight.current = { from, to, orbit, start: performance.now(), duration: flightMs };
    invalidate();
  };

  useEffect(() => {
    const orbitControls = new OrbitControls(camera, element);
    orbitControls.enableDamping = true;
    orbitControls.dampingFactor = 0.12;
    orbitControls.enablePan = false;
    orbitControls.zoomToCursor = true;
    orbitControls.rotateSpeed = 0.7;
    orbitControls.minPolarAngle = 0.2;
    orbitControls.maxPolarAngle = 1.42;
    orbitControls.minAzimuthAngle = -1.3;
    orbitControls.maxAzimuthAngle = 1.3;
    // A click also starts an interaction; only an actual camera change counts as moving.
    let interacting = false;
    orbitControls.addEventListener("start", () => { interacting = true; });
    orbitControls.addEventListener("end", () => { interacting = false; });
    orbitControls.addEventListener("change", () => {
      if (interacting) moved.current = true;
      invalidate();
    });
    controls.current = orbitControls;

    return () => {
      orbitControls.dispose();
      controls.current = null;
      placed.current = false;
    };
  }, [camera, element, invalidate]);

  // Starting view, and keeping it fitted while the window changes size.
  useEffect(() => {
    const home = overviewPose(layout, aspect);
    const orbitControls = controls.current!;
    orbitControls.minDistance = 3;
    orbitControls.maxDistance = home.position.distanceTo(home.target) * 1.35;

    if (!placed.current || (!moved.current && !seated.current)) {
      placed.current = true;
      flight.current = null;
      land(home, !seated.current);
    }
  }, [layout, aspect]);

  useEffect(() => {
    if (focus) {
      if (!seated.current) saved.current = current();

      const eye = new Vector3(...eyeOf(layout, focus));
      const { screen } = layout;
      const toScreen = new Vector3(0, screen.bottom + screen.height * 0.4, screen.z).sub(eye);
      const yaw = Math.atan2(toScreen.x, -toScreen.z);
      const pitch = Math.atan2(toScreen.y, Math.hypot(toScreen.x, toScreen.z)) - 0.05;

      const target = eye.clone().addScaledVector(direction(yaw, pitch), 5);
      flyTo({ position: eye, target, fov: seatFov(aspect) }, false);
      seated.current = { eye, yaw, pitch, centerYaw: yaw };
    } else if (seated.current) {
      const back = moved.current && saved.current ? saved.current : overviewPose(layout, aspect);
      flyTo(back, true);
      seated.current = null;
    }
  }, [focus?.seat.ticketId]);

  useEffect(() => {
    if (resetToken === 0) return;
    moved.current = false;
    flyTo(overviewPose(layout, aspect), true);
  }, [resetToken]);

  // While seated, dragging turns the head instead of orbiting the hall.
  useEffect(() => {
    let drag: { id: number; x: number; y: number } | null = null;

    const down = (event: PointerEvent) => {
      if (seated.current && event.isPrimary) drag = { id: event.pointerId, x: event.clientX, y: event.clientY };
    };
    const move = (event: PointerEvent) => {
      const seat = seated.current;
      if (!seat || !drag || event.pointerId !== drag.id || flight.current) return;

      const radiansPerPixel = MathUtils.degToRad(camera.fov) / height;
      seat.yaw = MathUtils.clamp(seat.yaw - (event.clientX - drag.x) * radiansPerPixel, seat.centerYaw - 1.9, seat.centerYaw + 1.9);
      seat.pitch = MathUtils.clamp(seat.pitch + (event.clientY - drag.y) * radiansPerPixel, -0.6, 0.8);
      drag = { id: drag.id, x: event.clientX, y: event.clientY };

      lookingAt.current.copy(seat.eye).addScaledVector(direction(seat.yaw, seat.pitch), 5);
      camera.lookAt(lookingAt.current);
      invalidate();
    };
    const up = () => { drag = null; };

    element.addEventListener("pointerdown", down);
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
    window.addEventListener("pointercancel", up);
    return () => {
      element.removeEventListener("pointerdown", down);
      window.removeEventListener("pointermove", move);
      window.removeEventListener("pointerup", up);
      window.removeEventListener("pointercancel", up);
    };
  }, [camera, element, height, invalidate]);

  // Frames are drawn only on demand, so each moving frame asks for the next one.
  useFrame(() => {
    const active = flight.current;
    if (!active) {
      if (controls.current?.enabled) controls.current.update();
      return;
    }

    const t = Math.min(1, (performance.now() - active.start) / active.duration);
    if (t >= 1) {
      flight.current = null;
      land(active.to, active.orbit);
      return;
    }

    const k = ease(t);
    const arc = Math.min(1.4, active.from.position.distanceTo(active.to.position) * 0.14);
    camera.position.lerpVectors(active.from.position, active.to.position, k);
    camera.position.y += Math.sin(Math.PI * k) * arc;
    lookingAt.current.lerpVectors(active.from.target, active.to.target, k);
    camera.fov = MathUtils.lerp(active.from.fov, active.to.fov, k);
    camera.lookAt(lookingAt.current);
    camera.updateProjectionMatrix();
    invalidate();
  });

  return null;
}
