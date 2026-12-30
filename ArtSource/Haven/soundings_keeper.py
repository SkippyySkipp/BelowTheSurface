"""Keeper's Point. The white daymark above the market on the eastern headland.

All dimensions use the Soundings metre frame, Y up and water at zero.
"""
from soundings_tools import *


UP = V(0, 1, 0)
WASH, MORTAR, TRIM = 'FFF3D5', 'B5AC9B', 'F4DEC0'
COPPER, OXIDE, GOLD = 'C76234', '48746B', 'EFA859'
IRON, GLASS, SHADOW = '303D48', '376174', '1B303A'
WALNUT, TAR, LARCH = '845332', '543D31', 'AC7140'


def ray(a):
    return V(cos(a), 0, sin(a))


def compass(y, radius, a):
    return UP*y+ray(a)*radius


def stitch(faces, base, count):
    """Bridge two successive clockwise rows, from ground to sky."""
    for i in range(count):
        a, b = base+i, base+(i+1) % count
        faces.append((a, a+count, b+count, b))


def lathe(label, levels, sides=32, smooth=True):
    verts, colors, faces = [], [], []
    for j, (height, radius, hue) in enumerate(levels):
        for k in range(sides):
            angle = k*tau/sides
            verts.append(compass(height, radius, angle))
            colors.append(tint(hue, .982+.018*cos(7*angle)))
        if j:
            stitch(faces, (j-1)*sides, sides)
    faces += [tuple(range(sides)), tuple(range(len(verts)-1, len(verts)-sides-1, -1))]
    obj = mesh(label, verts, faces, colors, 4, smooth)
    for i in (-2, -1):
        obj.data.polygons[i].use_smooth = False


def opening(y, angle, width, height, door=False):
    """Recess with a dressed arch, two reveals, sill and deep blue glazing."""
    normal = ray(angle)
    right = UP.cross(normal)

    def position(x, h, offset):
        r = 6.38-.074*(y+h-29)
        return compass(y+h, r+offset, angle)+right*x

    def frame(r):
        crown = height-width*.5
        return [(-r, 0), (r, 0)]+[(r*cos(j*pi/8), crown+r*sin(j*pi/8)) for j in range(9)]

    outlines = [(width*.5+.34, -.33, MORTAR), (width*.5+.32, .31, TRIM),
                (width*.5+.18, .39, WASH), (width*.5, .37, MORTAR), (width*.5, .091, SHADOW)]
    verts, colors, faces = [], [], []
    for row, (radius, depth, c) in enumerate(outlines):
        contour = frame(radius)
        for x, h in contour:
            verts.append(position(x, h, depth))
            colors.append(c)
        n = len(contour)
        if row:
            for j in range(n):
                a, b = (row-1)*n+j, (row-1)*n+(j+1) % n
                faces.append((a, b, b+n, a+n))
    faces.append(tuple(range(len(verts)-n, len(verts))))
    mesh('Dressed arch', verts, faces, colors, 4, False)
    bar('Sandstone sill', position(-width*.5-.54, 0, .23), position(width*.5+.54, 0, .23),
        .87, .28, MORTAR, 4, .039)
    if door:
        for j in range(7):
            x = width*((j+.5)/7-.5)
            bar('Oak door', position(x, .16, .16), position(x, height-width*.51, .16),
                width/7-.026, .078, WALNUT, 4, 0, normal)
        for h in (.63, 2.74):
            bar('Hook hinge', position(-.91, h, .23), position(.77, h, .23), .136, .081, IRON, 4, 0, normal)
    else:
        bar('Transom', position(-width*.5, height*.58, .167), position(width*.5, height*.58, .167),
            .09, .11, IRON, 4, 0, normal)
        bar('Mullion', position(0, .074, .167), position(0, height-.08, .167), .079, .096, IRON, 4, 0, normal)


def lighthouse(rng):
    lathe('Granite footing', [(25, 7.8, '817B70'), (28.8, 7.8, 'B6A790'),
          (29.12, 7.29, TRIM), (29.4, 6.73, TRIM), (29.58, 6.7, MORTAR)])
    lathe('Whitewashed shaft', [(29, 6.38, 'DDC9AD'), (31.2, 6.217, 'F1E3CA'),
          (39, 5.64, WASH), (48.4, 4.944, WASH), (51.7, 4.7, MORTAR)])
    # A partial bond of individual painted stones breaks up the lower foot.
    for row in range(23):
        y = 29.61+row*.919
        for j in range(16):
            if rng.random() > .34-row*.008:
                continue
            a = (j+.5*(row % 2))*tau/16
            left, right = a-.187, a+.187
            points = []
            for h in (y, y+.855):
                r = 6.38-.074*(h-29)+.045
                points += [compass(h, r, left+i*(right-left)*.25) for i in range(5)]
            mesh('Limewashed block', points, [(i, i+5, i+6, i+1) for i in range(4)],
                 tint('F7E9D2', rng.uniform(.81 if row < 6 else .905, 1.024)), 4, True)
    front = atan2(-300, -120)
    opening(29.64, front-.36, 2.35, 4.42, True)
    for i in range(4):
        a = front-.36+i*pi*.5
        opening(44.2, a, 1.21, 3.49)
        opening(36.33, a+.851, 1.06, 3.08)
    for j in range(4):
        p = ray(front-.36)*(7.57+.61*j)+UP*(29.36-j*.434)
        d = ray(front-.36+pi*.5)*1.86
        bar('Granite step', p-d, p+d, .947, .53, MORTAR, 4, .057)
    lathe('Corbel course', [(49.99, 4.744, MORTAR), (50.26, 5.03, WASH),
          (50.6, 5.088, MORTAR), (51.77, 5.78, 'B6A183'), (52.11, 6.41, TRIM)])
    for j in range(16):
        a = j*tau/16
        bar('Cast bracket', compass(50.53, 4.89, a), compass(52.45, 6.58, a),
            .407, .53, IRON, 4, .042)
    lathe('Gallery', [(52.06, 6.01, IRON), (52.37, 7.24, WALNUT),
          (52.9, 7.34, COPPER), (53.08, 7.19, GOLD), (53.14, 7.16, IRON)], 32, False)
    for h, radius, gauge in ((53.96, 6.93, .081), (55.08, 6.93, .138)):
        coil('Gallery rail', UP*h, UP, radius, gauge, IRON, steps=36, sides=6)
    for j in range(20):
        a = tau*j/20
        rod('Baluster', compass(52.98, 6.93, a), compass(55.15, 6.93, a), .112, IRON, sides=6)
        if j % 2 == 0:
            orb('Rail stud', compass(55.19, 6.93, a), (.174, .189, .174), GOLD, sides=6, rings=4)
    lathe('Watch room', [(52.91, 4.228, IRON), (53.66, 4.171, COPPER),
          (55.48, 4.14, 'D07839'), (55.62, 4.44, 'FEBD68'), (56.08, 4.43, IRON)], 20, False)
    for j in range(12):
        a = front+(j+.5)*tau/12
        rod('Window frame', compass(55.79, 4.01, a), compass(60.38, 4.01, a), .164, IRON, sides=7)
        # Opaque panes behind the Fresnel assembly, open bays to seaward.
        if j in range(3, 8):
            b = a+tau/12
            mesh('Shelter glazing', [compass(h, 3.981, ang) for h in (55.97, 60.3) for ang in (a, b)],
                 [(0, 1, 3, 2)], [SHADOW, SHADOW, GLASS, '78B5BA'], 4, False)
    orb('First-order optic', UP*58.13, (1.89, 2.033, 1.89), 'FFE7A2', 5, sides=18, rings=11)
    for i in range(-2, 3):
        coil('Lens prism', UP*(58.13+i*.591), UP, 1.93-.122*i*i, .106, 'FFB856', 5, 20, 5)
    lathe('Copper cupola', [(60.14, 4.31, IRON), (60.43, 5.29, IRON),
          (60.77, 5.317, '9E4730'), (60.99, 4.81, GOLD), (62.12, 4.27, COPPER),
          (63.27, 3.33, 'D96F41'), (64.09, 2.02, 'EB8348'), (64.58, .51, 'F0904A')])
    for i in range(12):
        a = i*tau/12
        tube('Standing seam', [compass(y, r, a) for y, r in
             ((60.94, 4.86), (62.14, 4.28), (63.29, 3.35), (64.14, 2.03), (64.59, .532))],
             .089, '9D5137', 4, 5)
    rod('Vent pipe', UP*64.3, UP*65.73, .56, IRON, 4, .49, 10)
    orb('Ball finial', UP*65.62, (.72, .86, .72), GOLD, sides=12, rings=7)
    rod('Lightning rod', UP*65.7, UP*69, .128, IRON, 4, .032, 7)
    # The keeper's low lean-to sits clear of the sea-facing door.
    box('Oil house', (8.74, 30.41, 1.47), (7.9, 5.29, 6.42), TRIM, 4, .12)
    for s in (-1, 1):
        box('Clay tiles', (8.74, 33.94, 1.47+s*1.727), (8.78, .37, 4.19), COPPER, 4,
            .051, (s*27, 0, 0))
    for x in (7.63, 10.21):
        box('Green shutter', (x, 31, -1.79), (1.24, 2.072, .215), OXIDE, 4, .02)
    box('Flue', (10.96, 34.64, 2.34), (1.01, 3.99, 1.18), MORTAR, 4, .04)


def crown(x, z):
    r = hypot((x-6)/72, z/35)
    # The lighthouse is on a level cut. On the western side the turf rolls
    # away to the dip above the shingle. Eastern timber rises behind the light.
    free = max(0, min(1, (hypot(x, z)-8)/9))
    return 28+free*(x*.117+z*.075+.91*sin(.127*x+.05*z)+.79*sin(.31*z-.061*x)
                    -4.2*r*r+.42*cos(.45*x+.26*z))


def rim(a, fraction=1):
    r = fraction*(1+.036*sin(7*a+.5)+.042*cos(4*a-.3)+.022*cos(13*a+.4))
    x, z = 6+71*r*cos(a), 34*r*sin(a)
    return V(x, crown(x, z), z)


def bedrock(rng):
    # Two interlocking bedding directions. Broad, dark slip planes cut under
    # a pale cap. The folded ribs are actual geometry for the morning light.
    n = 84
    verts, faces, colors = [], [], []
    for i, (v, f, hue) in enumerate(((0, 1.085, '454F58'), (.169, 1.065, '787270'),
            (.317, 1.054, '657074'), (.332, 1.049, '475264'), (.351, 1.057, '9F8C77'),
            (.56, 1.042, '777A80'), (.66, 1.039, '576572'), (.67, 1.042, '938776'),
            (.849, 1.029, '8F8779'), (.868, 1.027, '626975'), (.91, 1.029, 'A29A86'),
            (.98, 1, 'B5A485'), (1, .996, '6D7542'))):
        for j in range(n):
            a = j*tau/n
            p = rim(a, f+.012*sin(34*a+2*v)+.009*sin(21*a-2*v))
            slip = (1-v)*V(-5.67+.97*cos(12*a), 0, -4.25+.76*cos(17*a))
            y = -5+(p.y+5)*v+sin(pi*v)*(1.51*sin(7*a)+.72*cos(3*a+4*v))
            verts.append(V(p.x, y, p.z)+slip)
            colors.append(tint(hue, .925+.12*sin(21*a+v*3.5)+rng.uniform(-.068, .071)))
        if i:
            stitch(faces, n*(i-1), n)
    # Join the turf to the lip without a second boundary ring.
    for i in range(1, 13):
        f = .996*(13-i)/13
        for j in range(n):
            p = rim(j*tau/n, f)
            verts.append(p)
            shade = .85+.111*sin(p.x*.233+p.z*.195)+.059*cos(p.z*.37-p.x*.52)
            colors.append(tint('BCD15D' if i < 4 or p.z < 0 else '829643', shade))
        stitch(faces, len(verts)-2*n, n)
    center = len(verts)
    verts.append(V(6, 28, 0))
    colors.append(rgb('889A49'))
    for i in range(n):
        faces.append((center-n+i, center, center-n+(i+1)%n))
    faces.append(tuple(range(n)))
    mesh('Keeper cliff and turf', verts, faces, colors, 1, False)

    # Foliated granite with individual facets, upturned edges and bright seams.
    for i in range(41):
        a = tau*(i+.17*sin(i))/41
        p = rim(a, 1.008)
        axes = (rim(a+.023)-rim(a-.023)).normalized()
        axes.y = 0
        axes.normalize()
        outward = UP.cross(axes)
        w = rng.uniform(4.18, 8.63)
        angle = rng.uniform(-.33, .23)
        field = rng.choice(('7F7F7B', '89909A', '79797C', '9C9385', '8F8788'))
        pts, tinting, polys = [], [], []
        arris = [(-.98, -.69), (-1.04, .27), (-.78, .81), (-.27, 1),
                 (.49, .97), (.92, .63), (1.02, -.36), (.56, -.61)]
        # In the local frame (along shore, seaward, up) the arris runs clockwise.
        for layer, (f, width, gain) in enumerate(((0, 1.31, .68), (.28, 1.17, .77),
                (.438, 1.09, .96), (.45, 1.02, .65), (.48, 1.09, 1.11),
                (.733, 1, .88), (.892, .916, .99), (.975, .72, 1.21))):
            for k, (u, d) in enumerate(arris):
                t = f+sin(f*pi)*(.105*u*angle+.032*d)+u*.03
                v = p+V(-6.91, 0, -3.72)*(1-t)+axes*(w*u*width+angle*7*t)
                v += outward*(d*width*3.68+rng.uniform(-.31, .31))
                v.y = -4+t*(p.y+4)+.56*cos(a*16+u*3)
                pts.append(v)
                tinting.append(tint(field, gain*(.937+.111*sin(k+a))))
            if layer:
                stitch(polys, (layer-1)*8, 8)
        polys += [tuple(range(8)), tuple(range(63, 55, -1))]
        mesh('Tilted granite blade', pts, polys, tinting, 1, False)
        # Follow the actual four-sided facets. Small overhangs interrupt
        # the vertical shear planes and catch a narrow highlight from above.
        if i >= 17:
            cracks = random.Random(5839+i)
            for j in range(6):
                layer = (1, 1, 4, 5, 6, 6)[j]
                base = cracks.uniform(.17, .72)
                fall = cracks.uniform(-.36, .36)
                reach = cracks.uniform(.18, .581)
                edge, cast, faces = [], [], []
                for m in range(5):
                    k = layer*8+m+1
                    f = base+fall*(m*.5-1)+.047*sin(i+m)
                    at = pts[k].lerp(pts[k+8], max(.04, min(.97, f)))
                    lip = reach*(1.06-.211*(m-2)**2)
                    for offset, rise, col in ((-.51, -.73, .58), (.98, -.11, .84),
                                              (.91, .42, 1.12), (-.49, .67, 1.21)):
                        edge.append(at+(outward*offset+UP*rise)*lip)
                        cast.append(tint(field, col))
                    if m:
                        for d in range(3):
                            a = (m-1)*4+d
                            faces.append((a, a+1, a+5, a+4))
                mesh('Mineral lamina', edge, faces, cast, 1, False)
    for i in range(66):
        a = pi+pi*(i/65)+rng.uniform(-.23, .41)
        v = rim(a, rng.uniform(1.074, 1.195))
        r = rng.uniform(1.51, 6.38)
        p = V(v.x-4.8, -.23, v.z-3.18)
        orb('Wash boulder', p, (1.218*r, .783*r, r), rng.choice(('766F69', '716E71', 'A89982', '898076')),
            1, (rng.uniform(-17, 18), i*87, rng.uniform(-16, 23)), 8, 5)
        if i % 4 == 0:
            orb('Shingle', p-UP*.88, (r+3.18, 1.21, 4.22), 'C6AB78', 0, (0, i*48, 0), 9, 4)


def spruce(root, h, rng):
    """A lean trunk and scalloped, swept skirts, each with independent tips."""
    tip = V(rng.uniform(-.049, .044), 1, rng.uniform(-.041, .039))*h
    base = root-UP*.63
    rod('Fir trunk', base, base+tip*.93, h*.026, TAR, 4, h*.006, 6)
    shade = rng.choice(('355B42', '475F33', '245441', '354F3F', '546B39'))
    verts, colors, faces = [], [], []
    for j in range(6):
        turns = 6 if j < 4 else 5
        n = 2*turns
        yaw = rng.uniform(0, tau)
        u = j/6
        width = h*(.221-.139*u)*rng.uniform(.89, 1.13)
        seat = base+tip*(.169+.134*j)
        k = len(verts)
        verts.append(seat+UP*.019*h)
        colors.append(tint(shade, .58))
        for step in range(2):
            for i in range(n):
                a = i*tau/n+yaw+step*.091
                d = (1 if i%2 else .662)*rng.uniform(.84, 1.164)
                r = width*d*(.56 if step else 1)
                rise = (.114 if step else .022)-.046*(i % 2)+rng.uniform(-.024, .021)
                verts.append(seat+ray(a)*r+UP*rise*h)
                colors.append(tint(shade, (.96 if step else .74)+.41*u+.185*(i%2)))
        high = len(verts)
        verts.append(seat+UP*h*(.249 if j < 5 else .202))
        colors.append(tint('90AA46', .81+.23*u))
        for i in range(n):
            a, b = k+1+i, k+1+(i+1)%n
            faces.append((k, a, b))
            faces.append((a+n, high, b+n))
        stitch(faces, k+1, n)
    mesh('Wind-cut spruce', verts, faces, colors, 2, False)
    # Secondary sprays emerge on either side of the low branches, lifted
    # at the tips by the wind. The far trees need only their primary skirts.
    if root.z < 8 or h > 17:
        needle = random.Random(round(h*103))
        twig, spray, hues = [], [], []
        for rank in range(5):
            for j in range(7):
                angle = tau*j/7+rank*2.41+needle.uniform(-.31, .31)
                direction = ray(angle)
                tangent = ray(angle+pi/2)
                mid = base+tip*(.213+.137*rank)
                width = h*(.211-.021*rank)*needle.uniform(.74, 1.11)
                drift = width*direction+UP*h*needle.uniform(-.087, -.013)
                n = len(twig)
                twig.extend((mid+UP*.042*h, mid+.66*drift+tangent*.247*width,
                             mid+drift+UP*.018*h, mid+.66*drift-tangent*.247*width,
                             mid+.69*drift+UP*.044*h))
                hues.extend([tint(shade, w+.04*rank) for w in (.68, .87, 1.36, .76, 1.22)])
                spray.extend((n+k, n+(k+1)%4, n+4) for k in range(4))
        mesh('Spruce sprays', twig, spray, hues, 2, False)


def grove(rng):
    # Preserve the white daymark silhouette from the offshore viewing bearing.
    trees = [(-43, -12, 17), (-31, -13, 24), (-23, -8, 16), (-19, 2, 11),
             (17, -13, 16), (31, -19, 24), (45, -13, 29), (55, -4, 33)]
    for j in range(90):
        v = rim(j*2.39996, rng.uniform(.36, .919))
        if abs(v.x-.4*v.z)<11.5 or any(hypot(v.x-x, v.z-z)<5.9 for x, z, h in trees):
            continue
        trees.append((v.x, v.z, rng.uniform(10, 23)*(1.12 if v.x > 0 else .84)))
    for x, z, h in trees:
        spruce(V(x, crown(x, z), z), h, rng)
    for j in range(109):
        p = rim(2.39996*j, rng.uniform(.46, .986))
        r = rng.uniform(.86, 2.49)
        c = rng.choice(('59753C', '71883B', 'A2AB46', '916F45', '73904A', '9B9869'))
        orb('Gorse', p-UP*.226, (r*1.23, r*.856, r*.956), c, 2, (8, j*47, 12), 7, 4)
        if j % 3 == 1:
            orb('Gorse tips', p+V(.41*r, .28*r, .14), (r*.88, r*.55, r*.66),
                tint(c, 1.21), 2, (-9, j*38, 17), 7, 4)


def market(rng):
    # The piled pier is set out from the rock skirt, with a timber finger
    # returning to land at the eastern end. Open water shows under the caps.
    def wharf(x, y, z=0):
        return V(x, y, z-56.7)

    for s in (-1, 1):
        for i in range(10):
            x = -16+i*6
            p = wharf(x, 0, 4.2*s)
            h = 4.1 if i % 3 == 0 or i == 1 else 2.42
            rod('Tide post', p-UP*2.63, p+UP*h, .448, TAR, 4, .372, 8)
            if h > 4:
                for y in (2.66, 3.56):
                    rod('Manila wrap', p+UP*y, p+UP*(y+.21), .418, 'C89659', 4, sides=8)
                rod('Pier post cap', p+UP*h, p+UP*(h+.19), .416, LARCH, 4, .277, 8)
            if i > 0 and i % 2 == 0:
                bar('Cross brace', p-UP*.472, wharf(x-5.8, 1.5, 4.2*s), .302, .27, WALNUT, 4, 0)
        box('Runner', wharf(11, 1.376, 4.18*s), (55.61, .62, .53), WALNUT, 4, .037)
    for j in range(71):
        box('Decking', wharf(-16.39+j*.78, 1.908), (.763, .47, 9.24),
            tint(LARCH, rng.uniform(.79, 1.052)), 4, 0)
    box('Access pier', wharf(35, 1.867, 16), (4.37, .56, 24.3), LARCH, 4, .037)
    for z in (8, 14, 20):
        for x in (33.23, 36.77):
            rod('Pier pile', wharf(x, -1.22, z), wharf(x, 3.196, z), .31, TAR, 4, sides=7)
    for start, end in ((-16, -10), (-10, 2), (2, 20), (20, 38)):
        line = [wharf(start+(end-start)*k/12, 3.648-.951*sin(pi*k/12), -4.38) for k in range(13)]
        tube('Dock line', line, .083, 'CCAB77', 4, 5)
    for j, x in enumerate((-4.4, 8.04, 20.47)):
        width, high = 11.33, 9.31+j*.17
        for s in (-1, 1):
            q = x+s*(width*.5-.37)
            for z in (-2.19, 2.668):
                rod('Awning post', wharf(q, 2.12, z), wharf(q, 7.31, z), .173, WALNUT, 4, sides=7)
            rod('Ridge pole', wharf(q, 6.6), wharf(q, high+.43), .184, LARCH, 4, sides=7)
            for z in (-3.36, 3.29):
                bar('Spar', wharf(q, high-.07), wharf(q, 6.82, z), .184, .254, TAR, 4, .014)
        bar('Canvas ridge', wharf(x-width*.54, high), wharf(x+width*.54, high), .252, .267, TAR, 4)
        for stripe in range(11):
            start = x+width*(stripe/11-.5)
            color = ('F39233', 'FFAC40', 'E87931')[j] if stripe % 2 == 0 else 'FFF6D7'
            verts, faces, colors = [], [], []
            # Stitched panels relax between the poles and roll over each eave.
            for k in range(11):
                u = k*.2-1
                for i in range(4):
                    v = i/3
                    px = start+v*width/11
                    dip = .254*cos((px-x)*pi/width)
                    py = high-(high-6.94)*abs(u)-.29*sin(pi*abs(u))-dip+.078*sin(pi*v)
                    verts.append(wharf(px, py, u*3.47))
                    colors.append(tint(color, .929+.07*sin(pi*v)))
                    n = len(verts)-1
                    if k*i:
                        faces.append((n-5, n-1, n, n-4))
            mesh('Striped sailcloth', verts, faces, colors, 4, True)
            for side in (-1, 1):
                upper = verts[:4] if side < 0 else verts[-4:]
                lower = [p-UP*(.34+.32*sin(n*pi/3)) for n, p in enumerate(upper)]
                apron = [(n, n+1, n+5, n+4) for n in range(3)]
                mesh('Scallop valance', upper+lower, apron if side < 0 else [f[::-1] for f in apron],
                     color, 4, False)
        box('Stall frame', wharf(x, 3.041, -.93), (10.64, 1.77, 2), TAR, 4, .07)
        box('Counter', wharf(x, 3.92, -.93), (10.88, .32, 2.23), LARCH, 4, .039)
        for n in range(4):
            cx = x+2.64*(n-1.5)
            box('Fruit crate', wharf(cx, 4.26, -.83), (2.47, .67, 1.791), WALNUT, 4, .033)
            box('Crate rim', wharf(cx, 4.528, -1.738), (2.46, .139, .083), LARCH, 4, 0)
            hue = ('E8CF38', 'F19134', 'CF5030', '82B538')[(n+j)%4]
            for m in range(6):
                p = wharf(cx+.696*(m%3-1), 4.625+.247*(m%3 == 1), -.47-.74*(m//3))
                orb('Produce', p, (.391, .362, .379), tint(hue, rng.uniform(.92, 1.08)), 4, sides=6, rings=4)


def build(id):
    rng = random.Random(5571)
    bedrock(rng)
    grove(rng)
    lighthouse(rng)
    market(rng)
