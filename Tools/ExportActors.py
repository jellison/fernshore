"""Rebuild the three playable actors with Blender 4.3.2 in background mode.

Run from the repository root with
blender -b --factory-startup --python-exit-code 1 -P Tools/ExportActors.py
The staging folder is ignored by Git. No source model or game file is saved.
"""

from pathlib import Path
import json
import bpy


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Builds" / "Actors"


def read_glb(path):
    with path.open("rb") as glb:
        header = glb.read(20)
        if header[:4] != b"glTF" or header[16:20] != b"JSON":
            raise ValueError(f"Invalid GLB {path}")
        return json.loads(glb.read(int.from_bytes(header[12:16], "little")))


def export(actor):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT / "Models" / f"{actor}.blend"))
    scene = bpy.context.scene
    if scene.render.fps / scene.render.fps_base != 60:
        raise ValueError(f"{actor} needs 60 Hz action sampling")
    mesh, = (o for o in scene.objects if o.type == 'MESH')
    rig = mesh.find_armature()
    if not rig or [layer.name for layer in mesh.data.uv_layers] != ["Paint", "Line width"]:
        raise ValueError(f"{actor} needs a skinned mesh with the paint and outline UV maps")
    # Bake the active sculpt and remove the studio-only outline and lighting.
    # Godot reads the albedo from a StandardMaterial3D before adding its ink pass.
    if mesh.data.shape_keys:
        keys = mesh.data.shape_keys.key_blocks
        # Use exact key coordinates at full weight, avoiding a float round trip.
        if len(keys) == 2 and keys[1].value == 1 and not keys[1].mute:
            shape = keys[1]
        else:
            shape = mesh.shape_key_add(name="Baked", from_mix=True)
        points = [p.co.copy() for p in shape.data]
        mesh.shape_key_clear()
        for vertex, point in zip(mesh.data.vertices, points):
            vertex.co = point
    for modifier in list(mesh.modifiers):
        if modifier.type == 'SOLIDIFY':
            mesh.modifiers.remove(modifier)
    material = mesh.data.materials[0]
    mesh.data.materials.clear()
    mesh.data.materials.append(material)
    tree = material.node_tree
    image, = (n.image for n in tree.nodes if n.type == 'TEX_IMAGE')
    tree.nodes.clear()
    texture = tree.nodes.new('ShaderNodeTexImage')
    texture.image = image
    texture.extension = 'EXTEND'
    bsdf = tree.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = .89
    tree.links.new(texture.outputs['Color'], bsdf.inputs['Base Color'])
    output = tree.nodes.new('ShaderNodeOutputMaterial')
    tree.links.new(bsdf.outputs[0], output.inputs['Surface'])
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = mesh
    mesh.select_set(True)
    rig.select_set(True)
    # Attach every saved action for export, including the non-looping reactions.
    # Reopening the next file discards these temporary tracks.
    rig.animation_data_create()
    rig.animation_data.action = None
    tracks = rig.animation_data.nla_tracks
    for track in list(tracks):
        tracks.remove(track)
    for action in bpy.data.actions:
        track = tracks.new()
        track.name = action.name
        track.strips.new(action.name, 0, action)
        track.mute = True
    scene.frame_set(0)
    path = OUT / f"{actor}.glb"
    result = bpy.ops.export_scene.gltf(
        filepath=str(path), export_format='GLB', use_selection=True,
        export_vertex_color='NONE', export_animation_mode='ACTIONS',
        export_force_sampling=True, export_frame_range=False,
        export_optimize_animation_size=True, export_yup=True, export_anim_single_armature=False)
    if 'FINISHED' not in result:
        raise RuntimeError(f"Failed to export {actor}")
    data = read_glb(path)
    prior = read_glb(ROOT / "Game" / "Art" / path.name)
    required = {a["name"] for a in prior["animations"]}
    clips = {a["name"] for a in data["animations"]}
    if required - clips:
        raise ValueError(f"{actor} is missing actions {required - clips}")
    surface, = data["meshes"][0]["primitives"]
    if 'TEXCOORD_1' not in surface["attributes"] or len(data.get("images", [])) != 1:
        raise ValueError(f"Check the ink width and packed atlas for {actor}")
    if "baseColorTexture" not in data["materials"][0]["pbrMetallicRoughness"]:
        raise ValueError(f"Missing albedo texture for {actor}")
    triangles = data["accessors"][surface["indices"]]["count"] // 3
    print(f"{actor}   {triangles:,} triangles   {len(clips)} actions   {path}", flush=True)


if __name__ == "__main__":
    if not bpy.app.background:
        raise RuntimeError("Run in background mode to keep your editing session open")
    OUT.mkdir(parents=True, exist_ok=True)
    for name in ("Traveler", "Bracken", "Hunter"):
        export(name)
