"""Build the deck stores library in ship-local metres. Run with Python 3 + NumPy.
The fleet shader takes sRGB vertex colour and a one-based grain layer in alpha.
"""
from math import cos, sin, tau, pi
from pathlib import Path
import gzip
import struct

import numpy as np

root = Path(__file__).resolve().parents[1] / 'Assets/Shipwright/Resources'
X, Y, Z = np.eye(3)
oak, honey, dark = 0xB96331, 0xEEAB57, 0x582C1D
iron, edge, brass = 0x303340, 0x636573, 0xEEAB48
hemp, flax, leather = 0xDC9F58, 0xFFDB87, 0x813B20
linen, red, blue = 0xFFF2C8, 0xB63829, 0x20636E
kit = {}
points, indices = [], []


def strip(rows, color, layer=0, uv=(1, 1)):
    offset = len(points)
    n = len(rows[0])
    for i, row in enumerate(rows):
        for j, p in enumerate(row):
            c = color(i, j) if callable(color) else color
            points.append((*p, c >> 16, c >> 8 & 255, c & 255, layer,
                           j * uv[0] / (n - 1), i * uv[1] / (len(rows) - 1)))
            if i and j:
                k = offset + i * n + j
                indices.extend((k-n-1, k-n, k, k, k-1, k-n-1))


def finish(name):
    data = np.array(points, dtype='f,f,f,B,B,B,B,e,e')
    kit[name] = (data, np.asarray(indices, '<u2'))
    points.clear()
    indices.clear()


def circle(n):
    return np.linspace(0, tau, n+1)


def lathe(p, profile, color, axis=Y, n=12, layer=0, uv=(1, 1)):
    u = X if abs(axis[0]) < .99 else Z
    u = u - axis * (axis @ u)
    u /= np.linalg.norm(u)
    v = np.cross(axis, u)
    strip([[p + h*axis + r*(u*cos(a)+v*sin(a)) for a in circle(n)]
           for h, r in profile], color, layer, uv)


def tube(path, radius, color, axis=Y, n=6, rope=True):
    rings = []
    path = np.array(path)
    length = np.linalg.norm(np.diff(path, axis=0), axis=1).sum()
    for p, t in zip(path, np.gradient(path, axis=0)):
        u = np.cross(t, axis)
        u /= np.linalg.norm(u)
        v = np.cross(t/np.linalg.norm(t), u)
        rings.append([p + radius*(u*cos(a)+v*sin(a)) for a in circle(n)])
    strip(rings, color, 2 if rope else 0, (1, round(length/(9*radius))))


def board(p, size, color, yaw=0, tilt=0, bevel=0):
    # Use the board's long axis for the grain.
    f = Z*cos(yaw)+X*sin(yaw)
    u = X*cos(yaw)-Z*sin(yaw)
    axes = [u*cos(tilt)+Y*sin(tilt), Y*cos(tilt)-u*sin(tilt), f]
    sides = [a*s*.5 for a, s in zip(axes, size)]
    if bevel:
        # Plane the four long edges. Keep the end grain flat.
        length = int(np.argmax(size))
        a, b, c = sides[length], sides[length-1], sides[length-2]
        db = b * (bevel/np.linalg.norm(b))
        dc = c * (bevel/np.linalg.norm(c))
        rim = [b+c-dc, b+c-db, -b+c+db, -b+c-dc, -b-c+dc, -b-c+db, b-c-db, b-c+dc]
        strip([[p+side*a+v for v in rim+[rim[0]]] for side in (-1,1)],color,1,
              (6*(np.linalg.norm(b)+np.linalg.norm(c)),1.4*np.linalg.norm(a)))
        for side in (-1,1):
            start = len(points)
            for v in rim:
                points.append((*(p+side*a+v),color>>16,color>>8&255,color&255,1,
                               v@b/np.linalg.norm(b),v@c/np.linalg.norm(c)))
            for i in range(1,7):
                indices.extend((start,start+i,start+i+1))
        return
    for i, a in enumerate(sides):
        b, c = sides[i-1], sides[i-2]
        if b@b > c@c:
            b, c = c, b
        for sign in (-1, 1):
            strip([[p + sign*a + s*b + t*c for s in (-1, 1)] for t in (-1, 1)],
                  color, 1, (np.linalg.norm(b)*3, np.linalg.norm(c)*1.4))


def cooper(pail=False, probe=False):
    # Individual staves, slightly proud of the dark seams. Turn the rim inward
    # on the bucket so the open interior reads from above.
    n = 16 if pail else 20
    profile = [(0, .163), (.355, .216)] if pail else [
        (0, .292), (.095, .32), (.305, .367), (.48, .38),
        (.655, .367), (.865, .32), (.96, .292)]
    h, r = profile[-1]
    # Keep the original angular count for the 20 independently broken
    # staves. Crown the face of each board and turn the hoops more finely.
    sides = n if probe else 24 if pail else 32
    lathe(Y*0, [(y, w-.007) for y, w in profile], dark, n=n, uv=(1,1) if probe else (0,0))
    for j in range(n):
        def arc(y, w):
            angles = (.015,.985) if probe or pail else (.015,.5,.985)
            return [Y*y + w*(X*cos(a)+Z*sin(a)) for a in ((j+t)*tau/n for t in angles)]
        strip([arc(y, w) for y, w in profile] +
              [arc(h+.008, r-.008), arc(h+.008, r-.03), arc(h-.03, r-.035)],
              [0xC6713D, 0xAA5327, 0xD68240, 0xBC6030, 0xDA8445, 0xB56835, 0xC96C32][j%7],
              1, (.24, 1.2))
    if pail:
        lathe(Y*0, [(h-.025, r-.035), (.034, .14), (.034, 0)], 0x814225, n=n, layer=1)
        for s in (-1, 1):
            pivot = X*.217*s+Y*.307
            lathe(pivot,[(-.02,.035),(.012,.035),(.018,.031),(.018,0)],brass,s*X,10,uv=(0,0))
            lathe(pivot,[(.018,.018),(.023,.012),(.023,0)],iron,s*X,8,uv=(0,0))
        tube([Y*(.307+.255*sin(a))+X*.226*cos(a) for a in np.linspace(0, pi, 15)],
             .015, iron, Z, rope=False)
        lathe(Y*.557,[(-.078,0),(-.074,.021),(-.055,.026),(0,.022),
                      (.055,.026),(.074,.021),(.078,0)],honey,X,12,1)
    else:
        # Recessed plank head and a bung.
        for j in range(7):
            z0 = (j-3.5)*.074
            zs = np.linspace(z0+.001, z0+.073, 5)
            strip([[X*s*(.262**2-z*z)**.5 + Y*.934 + Z*z for s in (-1,1)] for z in zs],
                  honey if j%2 else 0xDB8943, 1)
        lathe(Y*0, [(.928,0),(.928,.27)], dark, n=n)
        lathe(X*.13+Y*.935+Z*.053, [(0,.047),(.012,.042),(.012,0)], leather, n=9)
    for y in ([.052, .284] if pail else [.087, .274, .686, .873]):
        d = .019 if pail else .031
        hoop = [(y+dy, np.interp(y+dy, *zip(*profile)) + dr)
                for dy,dr in [(-d,-.004),(-d,.009),(-d+.008,.017),(d-.008,.017),(d,.009),(d,-.004)]]
        lathe(Y*0, hoop, lambda i,j: edge if i in (1,4) else iron,
              n=sides, uv=(1,1) if probe else (0,0))
        if not pail:
            for a in circle(6)[:-1]:
                radial = X*sin(a)+Z*cos(a)
                p = Y*y+radial*(hoop[2][1]-.004)
                if probe:
                    lathe(p, [(-.014,0),(0,.017),(.014,0)], brass, n=6)
                else:
                    # Rivet heads face out of the band, including those
                    # on the taper below the bilge.
                    lathe(p,[(-.009,.016),(.006,.015),(.017*sin(pi/3),0)],
                          brass,radial,6,uv=(0,0))
    finish('pail' if pail else 'butt')


def coiling():
    # Continuous Flemish coil, with a short running end.
    path = []
    # Spend the extra vertices on the rounded strand rather than on tiny
    # chords near the centre. Preserve the last two turns and running end.
    for turn,steps in enumerate((15,18,20,23,23)):
        for a in np.linspace(turn*tau,(turn+1)*tau,steps+1)[:-1]:
            r = .082+.055*a/tau
            path.append(X*r*cos(a)+Z*r*sin(a)+Y*.028)
    path.append((.357,.028,0))
    path.extend([(.367,.028,.11),(.34,.028,.245),(.25,.028,.35),(.14,.028,.404)])
    tube(path,.027,flax,n=8)
    # The free end is whipped with two tight turns of tarred line.
    tangent = np.subtract(path[-1],path[-2])
    tangent /= np.linalg.norm(tangent)
    for i in range(2):
        p = np.array(path[-1]) - tangent*(.015+i*.011)
        lathe(p,[(-.006,.026),(0,.029),(.006,.026)],leather,tangent,8,uv=(0,0))
    finish('coil')
    # Flatten the strand against the planks to the previous six-sided height.
    y = kit['coil'][0]['f1']
    y[:] = .028 + (y-.028)*(.027*sin(pi/3)/.029)


def pin_rail(probe=False):
    # A pair of belaying pins with falls hung on them.
    for s in (-1,1):
        board(X*s*.44+Y*.455,(.108,.91,.152),oak,bevel=0 if probe else .012)
        board(X*s*.44+Y*.061,(.16,.122,.198),dark,bevel=0 if probe else .009)
        board(X*s*.44+Y*.84,(.117,.04,.161),brass)
        p = X*s*.204
        if probe:
            lathe(p, [(.59,0),(.62,.026),(.89,.03),(.93,.043),(1.009,.043),(1.03,0)],honey,n=8,layer=1)
        else:
            lathe(p,[(.59,0),(.61,.024),(.88,.029),(.902,.036),(.92,.031),
                     (.965,.043),(.996,.042),(1.018,.031),(1.03,0)],honey,n=12,layer=1)
        for j in range(4):
            tube([p+X*(.118+.011*j)*cos(a)+Y*(.54+.31*sin(a)+j*.027)
                  -Z*(.086+.035*j+.05*cos(a)) for a in circle(18 if probe else 20)],.021,
                 hemp if s<0 else flax,Z)
        for dy in (0,.041):
            tube([p+Y*(.714+dy)+X*.147*cos(a)-Z*(.14+.134*sin(a)) for a in circle(12)],.019,leather)
    board(Y*.787,(1.12,.087,.182),honey,bevel=0 if probe else .011)
    finish('pins')


def canvas(probe=False):
    # Rolled sailcloth with gathered ends, double seizings and a red selvedge.
    def cross(z, r, cloth=False, tie=False):
        # Shallow flutes deepen where the cloth bunches beneath the ties.
        gather = max(0,1-abs(abs(z)-.47)/.29)
        def radius(a):
            if not cloth or probe:
                return r
            fold = .5+.3*sin(6*a+2*z)+.2*cos(9*a-3*z)
            return r-(.003+.012*gather)*fold*sin(2*a)**2
        # Keep the height of the original 18-sided roll on the planks.
        rise = sin(4*tau/18) if cloth and not probe else 1
        return [Z*z + radius(a)*(X*(1.28*cos(a))+Y*(rise*sin(a))) + Y*.214
                for a in circle(18 if probe or tie else 24)]
    shape = [(-.78,.174),(-.735,.21),(-.57,.219),(-.464,.177),(-.38,.221),
             (-.12,.214),(.20,.218),(.4,.212),(.478,.177),(.62,.22),(.763,.204),(.776,.179)]
    if not probe:
        shape = [(-.78,.174),(-.754,.202),(-.69,.21),(-.57,.219),(-.505,.203),
                 (-.47,.18),(-.43,.203),(-.38,.221),(-.12,.214),(.20,.218),
                 (.365,.22),(.43,.203),(.47,.18),(.505,.203),(.595,.22),
                 (.69,.21),(.755,.204),(.776,.179)]
    strip([cross(z,r,True) for z,r in shape],lambda i,j: linen if j%5 else 0xEFDBAA,3,(2,2))
    for s in (-1,1):
        strip([cross(s*.771,0),cross(s*.777,.18)],0xE6CC98)
        strip([cross(s*.663,.217),cross(s*.695,.214)],red)
        strip([cross(s*.704,.214),cross(s*.717,.213)],red)
        for d in (-.019,.019):
            tube(cross(.47*s+d,.193,tie=True),.019,leather,Z)
        if not probe:
            # Short crossing turns on top of each double seizing.
            for dx in (-.014,.014):
                tube([X*dx+Y*(.420-.016*t*t)+Z*(s*.47+.056*t)
                      for t in np.linspace(-1,1,5)],.011,flax,X,n=5)
        tube([Z*(s*.782)+X*1.28*(.023+.14*a/(tau*2))*cos(a)+Y*(.214+(.023+.14*a/(tau*2))*sin(a))
              for a in np.linspace(0,2*tau,34)], .009,0xB78752,Z,n=4,rope=False)
    finish('roll')


def tools():
    # Low open box. A mallet, steel marlinespike and a reel of small stuff.
    board(Y*.04,(.503,.08,.94),dark,bevel=.012)
    for s in (-1,1):
        board(X*s*.227+Y*.136,(.058,.24,.98),oak)
        board(X*s*.226+Y*.253,(.063,.028,.983),honey,bevel=.007)
        board(Z*s*.455+Y*.16,(.426,.31,.067),oak,bevel=.014)
        for t in (-1,1):
            board(X*s*.229+Y*.16+Z*t*.365,(.067,.226,.048),iron)
            lathe(X*s*.265+Y*.211+Z*t*.365,[(-.016,0),(0,.017),(.018,0)], brass,n=6)
    board(Y*.12,(.4,.073,.853),blue)
    board(Z*.094+Y*.276,(.635,.07,.066),honey,.17,.06)
    lathe(X*.21+Z*.058+Y*.29,[(-.167,0),(-.167,.092),(-.147,.11),
        (.147,.11),(.167,.092),(.167,0)],oak,Z,10,1)
    for z in (-.064,.18):
        lathe(X*.21+Z*z+Y*.29,[(-.016,.112),(.016,.112)],brass,Z,10)
    lathe(X*.04+Y*.192, [(-.38,0),(-.20,.03),(-.16,.031)],edge,Z,8)
    lathe(X*.04+Y*.192, [(-.17,.044),(-.13,.044),(.02,.035),(.047,0)],leather,Z,8)
    lathe(X*.04+Y*.192, [(-.174,.045),(-.14,.045)],brass,Z,8)
    p = -X*.094-Z*.284
    lathe(p,[(.15,.094),(.18,.094),(.18,.062),(.326,.062),(.326,.094),(.351,.094),(.351,0)],honey)
    lathe(p,[(.18,.075),(.195,.085),(.31,.085),(.325,.075)],flax,layer=2,uv=(1,2))
    finish('tools')


def garland():
    board(Y*.049,(.326,.098,.934),oak,bevel=.014)
    for s in (-1,1):
        board(X*s*.136+Y*.103,(.054,.139,.935),honey,bevel=.009)
        board(Z*s*.45+Y*.097,(.336,.161,.051),dark)
    for j in range(4):
        lathe(Y*.18 + Z*(j-1.5)*.21,
              [(.102*sin(a),.102*cos(a)) for a in np.linspace(-pi/2,pi/2,7)],
              lambda i,j: 0x252936 if i<3 else 0x424858, n=12)
    finish('shot')


def grain(size):
    y,x = np.mgrid[:size,:size]*tau/size
    rng = np.random.default_rng(31)
    wood = 216 + 13*np.sin(x*9+np.cos(y)) + 7*np.sin(x*19+2*np.sin(y))
    for f in range(26,59):
        wood += rng.uniform(1,4)*np.cos(f*x+rng.uniform(0,tau)+2*np.sin(y))
    # One lengthwise repeat spans nine rope radii. Broad plies keep their
    # rounded shoulders at deck distance while fine fibres mip away.
    lay = 3*x + 3*y
    strand = 151 + 83*np.sqrt(.5+.5*np.cos(lay)) - 41*np.maximum(0, -np.cos(lay))**4
    strand += 10*np.cos(7*lay + y*3) + 6*np.sin(x*13-y*8)
    weave = 237 + 8*np.sin(y*43)+6*np.sin(x*47)+4*np.sin(x*7+y)
    values = np.stack([wood,strand,weave]) + rng.normal(0, 5, (3,size,size))
    rgba = np.full((3,size,size,4),255,np.uint8)
    rgba[:,:,:,:3] = values.clip(0,255)[:,:,:,None]
    return rgba


def bake(layouts):
    # StoreCover reads the three solid shapes from the original seven
    # records. Append finer display variants in the same order for DeckStores.
    kit.clear()
    cooper(probe=True)
    pin_rail(probe=True)
    canvas(probe=True)
    probes = kit.copy()
    kit.clear()
    cooper()
    cooper(True)
    coiling()
    pin_rail()
    canvas()
    tools()
    garland()
    # Mesh indices are shared by the renderer and StorePlan.Kind.
    assert list(kit) == ['butt', 'pail', 'coil', 'pins', 'roll', 'tools', 'shot']
    assert set(layouts) == {fleet + str(tier) for fleet in 'PBS' for tier in range(1, 10)}
    for key, items in layouts.items():
        assert {'butt', 'roll', 'coil', 'tools'} <= {item[0] for item in items}, key
        assert all(item[0] in kit and item[-1] > 0 for item in items), key
    print(f'{len(layouts)} decks, {sum(map(len, layouts.values()))} fittings')
    tex = grain(128)
    with gzip.GzipFile(str(root/'Dock/DeckStores.bytes'), 'wb', mtime=0) as file:
        file.write(struct.pack('<3i', *tex.shape[:2], len(kit)))
        file.write(tex.tobytes())
        records = [probes.get(name, part) for name,part in kit.items()]
        records.extend(kit[name] for name in kit if name in probes)
        for v, t in records:
            file.write(struct.pack('<2i', len(v),len(t)))
            file.write(v.tobytes())
            file.write(t.tobytes())


def stowage(layouts):
    # Walking uses the placements. Shot probes also read the three solid meshes.
    with (root/'Dock/Stowage.bytes').open('wb') as file:
        file.write(struct.pack('<i',len(layouts)))
        for key, items in sorted(layouts.items()):
            file.write(struct.pack('<2si',key.encode(),len(items)))
            for name,x,y,z,yaw,scale in items:
                file.write(struct.pack('<i5f',list(kit).index(name),x,y,z,yaw,scale))


if __name__ == '__main__':
    from Stowage import layouts
    plans = layouts()
    bake(plans)
    stowage(plans)
