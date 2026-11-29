"""Builds the cinema seat used by the 3D hall and exports it as glTF.

    blender --background --factory-startup --python scripts/blender/make_seat.py -- \
        --out Frontend/src/seating/three/models [--preview some/folder]

Two models come out: seat-high.glb for desktops and seat-low.glb for phones. Each has one mesh
per material ("Fabric", "Shell", "Metal"), so the web app can draw a whole hall with a few
instanced meshes and recolor only the fabric. Ambient occlusion is baked into vertex colors.

Blender axes: X is the seat width, +Y is where the sitter looks, Z is up.
"""

import argparse
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

BACK_TILT = math.radians(10)
BACK_PIVOT = Vector((0.0, -0.19, 0.47))

COLORS = {
    "Fabric": (0.80, 0.80, 0.80, 1.0),
    "Shell": (0.018, 0.016, 0.022, 1.0),
    "Metal": (0.55, 0.42, 0.22, 1.0),
}


def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found

    made = bpy.data.materials.new(name)
    made.use_nodes = True
    shader = made.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = COLORS[name]
    shader.inputs["Roughness"].default_value = {"Fabric": 0.9, "Shell": 0.45, "Metal": 0.3}[name]
    shader.inputs["Metallic"].default_value = 1.0 if name == "Metal" else 0.0
    return made


def link(name, mesh, mat):
    mesh.materials.append(material(mat))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def activate(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def set_shade(mesh, value):
    """Every part needs this attribute: joining fills a missing one with zero (black)."""
    layer = mesh.attributes.new("shade", "FLOAT", "POINT")
    for item in layer.data:
        item.value = value


def box(name, mat, size, center, radius, segments, taper=1.0, cuts=0, on_back=False, shade=1.0):
    """A rounded box. `taper` narrows the top, `on_back` places it on the tilted backrest
    and `shade` darkens its baked color."""
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)

    for vert in bm.verts:
        narrow = taper if vert.co.z > 0 else 1.0
        vert.co = Vector((vert.co.x * size[0] * narrow, vert.co.y * size[1], vert.co.z * size[2]))

    if radius > 0:
        bmesh.ops.bevel(
            bm, geom=list(bm.edges), offset=radius, segments=segments,
            profile=0.6, affect="EDGES", clamp_overlap=True)

    if cuts > 0:
        # Extra vertices on the flat faces give the baked shading something to live on.
        long_edges = [e for e in bm.edges if e.calc_length() > 0.12]
        bmesh.ops.subdivide_edges(bm, edges=long_edges, cuts=cuts, use_grid_fill=True)

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    place = Matrix.Translation(Vector(center))
    if on_back:
        place = Matrix.Translation(BACK_PIVOT) @ Matrix.Rotation(BACK_TILT, 4, "X") @ place
    mesh.transform(place)

    set_shade(mesh, shade)
    obj = link(name, mesh, mat)
    for polygon in mesh.polygons:
        polygon.use_smooth = True

    if radius > 0:
        # Keeps large faces flat while the rounded edges stay smooth.
        activate(obj)
        modifier = obj.modifiers.new("normals", "WEIGHTED_NORMAL")
        modifier.weight = 80
        modifier.keep_sharp = True
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    else:
        for polygon in mesh.polygons:
            polygon.use_smooth = False

    return obj


def cup_holder(x, y, z):
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.030, minor_radius=0.006, major_segments=20, minor_segments=6,
        location=(x, y, z))
    ring = bpy.context.object
    ring.data.materials.append(material("Metal"))
    bpy.ops.object.shade_smooth()

    bpy.ops.mesh.primitive_circle_add(vertices=20, radius=0.027, fill_type="NGON", location=(x, y, z - 0.001))
    hole = bpy.context.object
    hole.data.materials.append(material("Shell"))

    for part in (ring, hole):
        set_shade(part.data, 1.0)
    return [ring, hole]


def build_high():
    parts = [
        box("cushion", "Fabric", (0.455, 0.47, 0.13), (0, 0.045, 0.425), 0.052, 4, cuts=2),
        box("lumbar", "Fabric", (0.455, 0.125, 0.23), (0, 0.0, 0.105), 0.05, 4, cuts=1, on_back=True),
        box("middle", "Fabric", (0.465, 0.115, 0.23), (0, -0.002, 0.315), 0.048, 4, cuts=1, on_back=True),
        box("headrest", "Fabric", (0.41, 0.14, 0.18), (0, 0.012, 0.50), 0.062, 4, taper=0.86, cuts=1, on_back=True),
        box("backshell", "Fabric", (0.50, 0.06, 0.585), (0, -0.075, 0.28), 0.028, 3, taper=0.84, cuts=1,
            on_back=True, shade=0.62),
        box("pan", "Shell", (0.44, 0.43, 0.06), (0, 0.025, 0.34), 0.02, 2, cuts=1),
        box("pedestal", "Shell", (0.26, 0.24, 0.33), (0, -0.07, 0.17), 0.03, 2, cuts=1),
        box("foot", "Shell", (0.40, 0.34, 0.03), (0, -0.05, 0.015), 0.012, 2),
    ]

    for side in (-1, 1):
        parts.append(box("panel", "Shell", (0.062, 0.50, 0.30), (side * 0.262, -0.025, 0.41), 0.026, 3, cuts=1))
        parts.append(box("armpad", "Shell", (0.082, 0.52, 0.055), (side * 0.262, -0.005, 0.585), 0.025, 3, cuts=1))
        parts.append(box("trim", "Metal", (0.008, 0.40, 0.012), (side * 0.295, -0.01, 0.50), 0.003, 1))
        parts.extend(cup_holder(side * 0.262, 0.195, 0.6135))

    return parts


def build_low():
    parts = [
        box("cushion", "Fabric", (0.455, 0.47, 0.13), (0, 0.045, 0.425), 0.04, 1),
        box("back", "Fabric", (0.46, 0.12, 0.56), (0, 0.0, 0.29), 0.045, 1, taper=0.9, on_back=True),
        box("backshell", "Fabric", (0.50, 0.05, 0.55), (0, -0.075, 0.27), 0.0, 1, taper=0.86, on_back=True, shade=0.62),
        box("pedestal", "Shell", (0.28, 0.26, 0.37), (0, -0.07, 0.185), 0.0, 1),
    ]

    for side in (-1, 1):
        parts.append(box("arm", "Shell", (0.07, 0.50, 0.34), (side * 0.262, -0.015, 0.44), 0.022, 1))

    return parts


def join_by_material(parts):
    """One object per material, named after it."""
    # Grouped up front: joining deletes the merged objects.
    groups = {name: [p for p in parts if p.data.materials[0].name == name] for name in COLORS}

    joined = []
    for name, group in groups.items():
        if not group:
            continue

        activate(group[0])
        for other in group[1:]:
            other.select_set(True)
        if len(group) > 1:
            bpy.ops.object.join()

        result = bpy.context.view_layer.objects.active
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        result.name = name
        result.data.name = name
        joined.append(result)

    return joined


def bake_occlusion(objects, floor_of_light):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 96

    if scene.world is None:
        scene.world = bpy.data.worlds.new("world")
    scene.world.light_settings.distance = 0.16

    floor = box("floor", "Shell", (2.0, 2.0, 0.02), (0, 0, -0.011), 0.0, 1)

    for obj in objects:
        colors = obj.data.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="POINT")
        obj.data.color_attributes.active_color = colors
        activate(obj)
        bpy.ops.object.bake(type="AO", target="VERTEX_COLORS")

        # Soften: parts that overlap would otherwise bleed pure black onto visible faces.
        shades = [item.value for item in obj.data.attributes["shade"].data]
        for item, shade in zip(obj.data.color_attributes["Color"].data, shades):
            value = (floor_of_light + (1.0 - floor_of_light) * item.color[0]) * shade
            item.color = (value, value, value, 1.0)

    bpy.data.objects.remove(floor, do_unlink=True)


def export(objects, path):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=str(path), export_format="GLB", use_selection=True, export_apply=True,
        export_yup=True, export_texcoords=False, export_normals=True,
        export_materials="EXPORT", export_vertex_color="ACTIVE",
        export_all_vertex_colors=False, export_animations=False)


def triangles(objects):
    total = 0
    for obj in objects:
        obj.data.calc_loop_triangles()
        total += len(obj.data.loop_triangles)
    return total


def render_preview(objects, path):
    """Three seats from the front and the back, so the model can be judged by eye."""
    scene = bpy.context.scene

    fabric = bpy.data.materials["Fabric"]
    nodes = fabric.node_tree.nodes
    tint = nodes.new("ShaderNodeVertexColor")
    tint.layer_name = "Color"
    mix = nodes.new("ShaderNodeMixRGB")
    mix.blend_type = "MULTIPLY"
    mix.inputs["Fac"].default_value = 1.0
    mix.inputs["Color2"].default_value = (0.36, 0.025, 0.04, 1.0)
    fabric.node_tree.links.new(tint.outputs["Color"], mix.inputs["Color1"])
    fabric.node_tree.links.new(mix.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])

    for offset in (-0.62, 0.62):
        for obj in objects:
            copy = obj.copy()
            copy.location.x += offset
            scene.collection.objects.link(copy)

    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value = (0.05, 0.045, 0.065, 1.0)

    for location, energy in (((2.0, 2.2, 2.6), 90), ((-2.4, 1.0, 1.6), 35), ((0.5, -2.2, 2.4), 60)):
        light = bpy.data.lights.new("light", "AREA")
        light.energy = energy
        light.size = 1.5
        lamp = bpy.data.objects.new("lamp", light)
        lamp.location = location
        lamp.rotation_euler = (Vector((0, 0, 0.6)) - Vector(location)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lamp)

    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.lens = 55
    scene.collection.objects.link(camera)
    scene.camera = camera

    scene.cycles.samples = 48
    scene.render.resolution_x = 900
    scene.render.resolution_y = 620

    for view, location in (("front", (1.7, 2.6, 1.7)), ("back", (-1.6, -2.7, 1.8))):
        camera.location = location
        camera.rotation_euler = (Vector((0, 0, 0.55)) - Vector(location)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(path.with_name(f"{path.name}-{view}.png"))
        bpy.ops.render.render(write_still=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--preview", type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    args.out.mkdir(parents=True, exist_ok=True)

    for name, build, floor_of_light in (("seat-high", build_high, 0.34), ("seat-low", build_low, 0.55)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        objects = join_by_material(build())
        bake_occlusion(objects, floor_of_light)

        target = (args.out / f"{name}.glb").resolve()
        export(objects, target)
        print(f"SEAT {name}: {triangles(objects)} triangles, {target.stat().st_size} bytes")

        if args.preview:
            args.preview.mkdir(parents=True, exist_ok=True)
            render_preview(objects, (args.preview / name).resolve())


main()
