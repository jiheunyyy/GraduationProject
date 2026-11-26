"""GLB -> OBJ/MTL (+ textures) without external libraries. Static geometry only: node transforms are baked in,
skins/animations are dropped (bind pose), materials keep base colour and base colour texture."""
import json, struct, sys, os, math, glob

def mat_identity(): return [[1 if i==j else 0 for j in range(4)] for i in range(4)]
def mat_mul(a, b): return [[sum(a[i][k]*b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]
def mat_from_node(n):
    if 'matrix' in n:
        m = n['matrix']; return [[m[c*4+r] for c in range(4)] for r in range(4)]  # column-major -> rows
    t = n.get('translation', [0,0,0]); q = n.get('rotation', [0,0,0,1]); s = n.get('scale', [1,1,1])
    x,y,z,w = q
    R = [[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
         [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
         [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]]
    M = mat_identity()
    for r in range(3):
        for c in range(3): M[r][c] = R[r][c]*s[c]
        M[r][3] = t[r]
    return M
def xform_point(M, p): return [M[r][0]*p[0]+M[r][1]*p[1]+M[r][2]*p[2]+M[r][3] for r in range(3)]
def xform_dir(M, p):
    v = [M[r][0]*p[0]+M[r][1]*p[1]+M[r][2]*p[2] for r in range(3)]
    l = math.sqrt(sum(c*c for c in v)) or 1; return [c/l for c in v]

CTYPE = {5120:('b',1),5121:('B',1),5122:('h',2),5123:('H',2),5125:('I',4),5126:('f',4)}
NCOMP = {'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}

def convert(path, outdir):
    b = open(path,'rb').read()
    jl = struct.unpack_from('<I', b, 12)[0]; j = json.loads(b[20:20+jl])
    off = 20+jl; bins = []
    while off < len(b):
        cl, ct = struct.unpack_from('<II', b, off); off += 8
        if ct == 0x004E4942: bins.append(b[off:off+cl])
        off += cl
    bin0 = bins[0] if bins else b''
    def read(acc_i):
        a = j['accessors'][acc_i]; bv = j['bufferViews'][a['bufferView']]
        fmt, sz = CTYPE[a['componentType']]; n = NCOMP[a['type']]
        base = bv.get('byteOffset',0) + a.get('byteOffset',0); stride = bv.get('byteStride', sz*n)
        out = []
        for i in range(a['count']):
            v = struct.unpack_from('<'+fmt*n, bin0, base + i*stride)
            if a.get('normalized') and fmt in 'BH': v = tuple(c/(255 if fmt=='B' else 65535) for c in v)
            out.append(v if n > 1 else v[0])
        return out
    name = os.path.splitext(os.path.basename(path))[0]
    os.makedirs(outdir, exist_ok=True)
    # textures
    tex_files = {}
    for ii, img in enumerate(j.get('images', [])):
        bv = j['bufferViews'][img['bufferView']]; data = bin0[bv.get('byteOffset',0):bv.get('byteOffset',0)+bv['byteLength']]
        ext = '.png' if img.get('mimeType','').endswith('png') else '.jpg'
        fn = f"{name}_tex{ii}{ext}"; open(os.path.join(outdir, fn),'wb').write(data); tex_files[ii] = fn
    mtl = [f"# converted from {os.path.basename(path)}"]
    mat_names = []
    for mi, m in enumerate(j.get('materials', [])):
        mn = (m.get('name') or f'mat{mi}').replace(' ','_'); mat_names.append(mn)
        pbr = m.get('pbrMetallicRoughness', {}); c = pbr.get('baseColorFactor', [1,1,1,1])
        mtl += [f"newmtl {mn}", f"Kd {c[0]:.4f} {c[1]:.4f} {c[2]:.4f}", "Ks 0 0 0", f"d {c[3]:.3f}"]
        if 'baseColorTexture' in pbr:
            src = j['textures'][pbr['baseColorTexture']['index']]['source']; mtl.append(f"map_Kd {tex_files[src]}")
    if not mat_names: mat_names = ['default']; mtl += ["newmtl default", "Kd 0.8 0.8 0.8"]
    obj = [f"# converted from {os.path.basename(path)}", f"mtllib {name}.mtl"]
    vcount = ncount = tcount = 0; tris = 0
    def visit(ni, parent):
        nonlocal vcount, ncount, tcount, tris
        n = j['nodes'][ni]; M = mat_mul(parent, mat_from_node(n))
        if 'mesh' in n:
            mesh = j['meshes'][n['mesh']]
            for pi, pr in enumerate(mesh.get('primitives', [])):
                if pr.get('mode', 4) != 4: continue
                pos = read(pr['attributes']['POSITION']); nor = read(pr['attributes']['NORMAL']) if 'NORMAL' in pr['attributes'] else None
                uv = read(pr['attributes']['TEXCOORD_0']) if 'TEXCOORD_0' in pr['attributes'] else None
                idx = read(pr['indices']) if 'indices' in pr else list(range(len(pos)))
                obj.append(f"o {(mesh.get('name') or 'mesh').replace(' ','_')}_{ni}_{pi}")
                for p in pos: q = xform_point(M, p); obj.append(f"v {q[0]:.6f} {q[1]:.6f} {q[2]:.6f}")
                if nor:
                    for p in nor: q = xform_dir(M, p); obj.append(f"vn {q[0]:.4f} {q[1]:.4f} {q[2]:.4f}")
                if uv:
                    for t in uv: obj.append(f"vt {t[0]:.5f} {1-t[1]:.5f}")
                obj.append(f"usemtl {mat_names[pr['material']] if 'material' in pr else mat_names[0]}")
                for k in range(0, len(idx)-2, 3):
                    f = []
                    for i in idx[k:k+3]:
                        s = str(vcount+i+1)
                        if uv or nor: s += '/' + (str(tcount+i+1) if uv else '')
                        if nor: s += '/' + str(ncount+i+1)
                        f.append(s)
                    obj.append("f " + " ".join(f)); tris += 1
                vcount += len(pos); ncount += len(nor) if nor else 0; tcount += len(uv) if uv else 0
        for c in n.get('children', []): visit(c, M)
    scene = j['scenes'][j.get('scene', 0)]
    for ni in scene['nodes']: visit(ni, mat_identity())
    open(os.path.join(outdir, name + '.obj'),'w').write("\n".join(obj) + "\n")
    open(os.path.join(outdir, name + '.mtl'),'w').write("\n".join(mtl) + "\n")
    print(f"{name}: {tris} tris, {len(mat_names)} materials, {len(tex_files)} textures")

src, dst = sys.argv[1], sys.argv[2]
for p in sorted(glob.glob(src + '/*.glb')):
    convert(p, os.path.join(dst, os.path.splitext(os.path.basename(p))[0]))
