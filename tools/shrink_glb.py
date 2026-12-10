"""Shrink the embedded textures of .glb files in place (largest side <= MAX), for the web build.
Usage: python -I tools/shrink_glb.py <folder> [max] [--dry]
The original 4K models stay in E:\\Tikshuv Games\\Touch Grass - Production Report."""
import io, json, struct, sys, pathlib
from PIL import Image

def pad4(b, fill=b'\0'):
    return b + fill * ((4 - len(b) % 4) % 4)

def shrink(path, mx, dry):
    data = path.read_bytes()
    magic, ver, _ = struct.unpack_from('<III', data, 0)
    assert magic == 0x46546C67, path
    off, chunks = 12, []
    while off < len(data):
        ln, typ = struct.unpack_from('<II', data, off)
        chunks.append((typ, data[off + 8: off + 8 + ln])); off += 8 + ln
    js = json.loads(chunks[0][1].decode('utf8'))
    binc = chunks[1][1] if len(chunks) > 1 else b''
    views = js.get('bufferViews', [])
    img_views = {}
    report = []
    for im in js.get('images', []):
        if 'bufferView' not in im: continue
        bv = views[im['bufferView']]
        raw = binc[bv.get('byteOffset', 0): bv.get('byteOffset', 0) + bv['byteLength']]
        pic = Image.open(io.BytesIO(raw))
        report.append(pic.size)
        if max(pic.size) <= mx: continue
        s = mx / max(pic.size)
        pic = pic.resize((max(1, round(pic.width * s)), max(1, round(pic.height * s))), Image.LANCZOS)
        out = io.BytesIO()
        if im.get('mimeType') == 'image/jpeg':
            pic.convert('RGB').save(out, 'JPEG', quality=88)
        else:
            pic.save(out, 'PNG', optimize=True)
        img_views[im['bufferView']] = out.getvalue()
    if dry or not img_views:
        return report, 0
    # rebuild the BIN chunk view by view, keeping 4-byte alignment
    newbin, order = bytearray(), sorted(range(len(views)), key=lambda i: views[i].get('byteOffset', 0))
    for i in order:
        bv = views[i]
        blob = img_views.get(i) or binc[bv.get('byteOffset', 0): bv.get('byteOffset', 0) + bv['byteLength']]
        while len(newbin) % 4: newbin.append(0)
        bv['byteOffset'] = len(newbin); bv['byteLength'] = len(blob)
        newbin += blob
    newbin = pad4(bytes(newbin))
    js['buffers'][0]['byteLength'] = len(newbin)
    jb = pad4(json.dumps(js, separators=(',', ':')).encode('utf8'), b' ')
    total = 12 + 8 + len(jb) + 8 + len(newbin)
    path.write_bytes(struct.pack('<III', magic, ver, total) + struct.pack('<II', len(jb), 0x4E4F534A) + jb
                     + struct.pack('<II', len(newbin), 0x004E4942) + newbin)
    return report, len(data) - total

if __name__ == '__main__':
    folder = pathlib.Path(sys.argv[1]); mx = int(sys.argv[2]) if len(sys.argv) > 2 and sys.argv[2].isdigit() else 1024
    dry = '--dry' in sys.argv
    saved = 0
    for p in sorted(folder.rglob('*.glb')):
        rep, s = shrink(p, mx, dry); saved += s
        print(p.name, rep, '' if dry else f'-{s // 1024} KB')
    print('saved MB', saved // (1 << 20))
