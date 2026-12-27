"""Read-only source audit. Run with Blender in background and factory startup."""
import math
from pathlib import Path

import bpy

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
ASSETS = REPO / 'Assets/BelowTheSurface/Resources/Haven'


def audit():
    if not bpy.app.background:
        raise RuntimeError("Run in an independent background instance.")
    problems = []
    files = models = meshes = images = 0
    seen = set()
    for row in (HERE / 'PETREL.md').read_text(encoding='utf8').splitlines():
        if not row.startswith('| ') or '.blend |' not in row:
            continue
        _, filename, script, names, _ = [v.strip() for v in row.split('|')]
        path = HERE / filename
        for source in script.split(' and '):
            if not (HERE / source).is_file():
                problems.append((filename, source, 'generator missing'))
        if not path.is_file():
            problems.append((filename, 'source missing'))
            continue
        bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
        files += 1
        for image in bpy.data.images:
            if image.source != 'FILE' or image.packed_file or not image.filepath:
                continue
            images += 1
            absolute = Path(bpy.path.abspath(image.filepath)).resolve()
            if not image.filepath.startswith('//') or not absolute.is_relative_to(REPO) or not absolute.is_file():
                problems.append((filename, image.name, 'image missing or not portable'))
        for stem in names.split(','):
            key = 'Marine' + stem.strip()
            models += 1
            if key in seen:
                problems.append((filename, key, 'duplicate export'))
            seen.add(key)
            if not all((ASSETS / (key + suffix)).is_file() for suffix in ('.fbx', '.fbx.meta')):
                problems.append((filename, key, 'missing FBX or meta'))
            for kind in ('Solid', 'Trim'):
                name = key + kind
                obj = bpy.context.scene.objects.get(name)
                if not obj or obj.type != 'MESH':
                    problems.append((filename, name, 'source object missing'))
                    continue
                mesh = obj.data
                meshes += 1
                if not mesh.polygons or len(mesh.uv_layers) != 3 or not mesh.color_attributes.get('Cove'):
                    problems.append((filename, name, 'geometry, UV or color'))
                if any(not (.98 < v.normal.length < 1.02 and math.isfinite(v.co.length)) for v in mesh.vertices):
                    problems.append((filename, name, 'position or normal'))
                if any(not (p.area > 0 and math.isfinite(p.area)) for p in mesh.polygons):
                    problems.append((filename, name, 'zero area'))
        print('CHECKED', filename, len(problems), flush=True)
    for problem in problems:
        print('SOURCE ISSUE', *problem)
    print(f'SOURCES files={files} models={models} objects={meshes} images={images} issues={len(problems)}', flush=True)
    if problems or files < 81 or models < 424 or meshes != 2 * len(seen):
        raise RuntimeError('Review source audit findings.')


if __name__ == '__main__':
    audit()
