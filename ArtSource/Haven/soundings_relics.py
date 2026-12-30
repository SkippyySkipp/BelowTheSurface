"""The broken hold, the fallen ring and Last Signal. Dimensions in dive metres."""
from soundings_tools import *


UP, FRONT, RIGHT = V(0, 1, 0), V(0, 0, -1), V(1, 0, 0)
OAK, TAR, ASH, LINE = '815134', '3C312B', 'AE8051', '655640'
GOLD, OXIDE, BRASS = 'DFAC59', '407D72', 'AB713B'
IRON, STEEL, DARK = '364957', '81929A', '152633'
LENS, HOT = 'FFA333', 'FFE8A2'


def sweep(label, rings, color, kind, flip=False, smooth=False):
    """Capped solid from successive bevel profiles. Rings wind around the path."""
    n = len(rings[0])
    end = n*(len(rings)-1)
    faces = [tuple(reversed(range(n))), tuple(range(end, end+n))]
    for k in range(0, end, n):
        for j in range(n):
            a, b = k+j, k+(j+1) % n
            faces.append((a, b, b+n, a+n))
    if flip:
        faces = [f[::-1] for f in faces]
    return mesh(label, [v for ring in rings for v in ring], faces, color, kind, smooth)


def profile(radius, depth, bevel):
    a, b = radius-bevel, depth-bevel
    return [(radius, b), (a, depth), (-a, depth), (-radius, b),
            (-radius, -b), (-a, -depth), (a, -depth), (radius, -b)]


def landscape(site, rng):
    # The interrupted cliff walks face into the channel. The right rim of the
    # rift falls away to the north while the left buttresses get taller.
    slate = {3:'69767A', 7:'526675', 8:'485D72'}[site]
    for side in (-1, 1):
        for bay, z in enumerate((-5.5, -1, 3., 7., 10.8)):
            steps = {3:(1, 2, 2, 3, 2), 7:(3, 4, 6, 5, 6),
                     8:(4, 5, 7, 8, 9)}[site][bay]
            if side > 0:
                steps = max(1, steps-(7 if site == 8 else 2))
            if site == 3 and side < 0:
                steps = 1
            ledge = rng.uniform(7.7, 9.5)
            for i in range(steps):
                at = V(side*(ledge+.52*i), i*1.28+.16, z+rng.uniform(-.55, .55))
                q = (rng.uniform(-5, 6), rng.uniform(-18, 18), side*rng.uniform(4, 11))
                w = rng.uniform(2.2, 3.25)
                stone('Fractured shelf', at, (w, 1.12, 3.2), tint(slate, rng.uniform(.69, 1.07)), q)
                if (bay+i) % 2 == 0:
                    stone('Shale lip', at+UP*.31, (w+.22, .48, 3.13), slate, q)
                if site == 8 and i > 0:
                    for k in range(6):
                        p = at+rotate((-side*(w-.27), .48+.076*sin(k), k*.29-.7), q)
                        r = rng.uniform(.022, .066)
                        rod('Blue encrustation', p-UP*.36, p, r, '25A4B8', 4, r*.42, 5)
                        orb('Cold polyp', p, (r, 1.28*r, r), '44D1EA', 5, sides=5, rings=3)
        for j in range(32):
            z, x = rng.uniform(-7.6, 11), side*rng.uniform(3.6, 7.1)
            r = rng.uniform(.18, 1.1)*(1 if abs(x) > 5 else .41)
            stone('Talus', (x, -.05, z), (1.3*r, .63*r, r), slate, (7, 61*j, -9))
            if site == 3 and j % 4 == 0:
                tuft('Eelgrass', (x-side*r, -.06, z), rng.uniform(.51, 1.42), 313+j+side, True)
            if j % 5 == 0:
                orb('Drift of fines', (x, -.15, z), (r+1, .27+r*.27, 1.6*r+.38),
                    'B39D78' if site == 3 else '857E6C', 0, (0, 31*j, 0), 10, 5)
        for j in range(31):
            r = rng.uniform(.038, .164)
            at = (side*rng.uniform(1.4, 5.1), .013, rng.uniform(-7, 8))
            orb('Spall', at, (r*1.17, .59*r, r), tint(slate, rng.uniform(.74, 1.35)),
                1, (9, 72*j, 12), 6, 4)
        # Hard breaks in the softer strata. Each angular blade is undercut
        # below its upper rim, with iron-stained fissures between beds.
        for k in range(11):
            p = V(side*rng.uniform(6.95, 8.54), -.61, -5+k*1.52)
            h = rng.uniform(.68, 2.3)*(1 if site == 3 else 1.55)
            if site == 8:
                h *= 2.1 if side < 0 else .39
            q = (rng.uniform(-12, 12), rng.uniform(-23, 25), -side*rng.uniform(6, 19))
            radii = [rng.uniform(.7, 1.25) for _ in range(9)]
            paths, colors = [], []
            for y, width, value in ((0, 1.1, .51), (.37, 1, .73), (.46, .91, .58),
                                    (.5, 1.03, .86), (.86, .94, .95), (1, .81, 1.14)):
                ring = []
                for j, r in enumerate(radii):
                    a = j*tau/9
                    x = 1.37*r*width*cos(a)
                    z = 1.76*r*width*sin(a)
                    ring.append(p+rotate((x, y*h+rng.uniform(-.077, .077), z), q))
                    colors.append(tint(slate, value*rng.uniform(.84, 1.1)))
                paths.append(ring)
            sweep('Cleaved shale', paths, colors, 1, True)
            if site == 8:
                # Dots of living blue encrust the actual fracture edge.
                for a, b in zip(paths[4], paths[4][1:]+paths[4][:1]):
                    if (a.x+b.x)*side*.5 > abs(p.x):
                        continue
                    for j in range(4):
                        at = a.lerp(b, j*.25)
                        r = rng.uniform(.025, .066)
                        orb('Bioluminescent seam', at, (r, 1.28*r, r), '3DBBD7', 5, sides=5, rings=3)
        for j in range(9):
            # Narrow ribbons of pale silt run along the direction of flow.
            width = rng.uniform(.19, .51)
            x = side*rng.uniform(2.11, 5.78)
            z = rng.uniform(-7.24, 3.89)
            span = rng.uniform(2.2, 5.7)
            points, colors, faces = [], [], []
            for k in range(14):
                t = k/13
                at = V(x+.161*sin(t*3.45+j), -.056, z+t*span)
                for u in range(5):
                    bulge = sin(pi*t)*sin(pi*u*.25)
                    points.append(at+V((u-2)*width, bulge*width*.54, .017*sin(k+u)))
                    colors.append(tint('AB916F' if site==3 else '8B816F', .77+.32*bulge))
                    n = len(points)-1
                    if k*u:
                        faces.append((n-6, n-1, n, n-5))
            mesh('Scoured drift', points, faces, colors, 0)


def wreck(rng):
    pitch = (4, -18, -12)

    def hull(x, y, z):
        return V(.4, -.38, 3)+rotate((x, y, z), pitch)

    def board(s, y, z, offset=0):
        w = (3.14-.034*z*z)*sin(1.8*sqrt(max(.003, y/4.2)))
        return hull(s*(w+offset), y+.026*max(0, z-2.1)**2, z)

    # The breaching end is open. The square floors turn into curved futtocks.
    for side in (-1, 1):
        for j in range(14):
            z = j-6.5
            top = (rng.uniform(.45, 2.6) if j < 3 else 4.24)
            if j == 1 and side < 0:
                top = 4.74
            path = [board(side, top*(k/8)**2, z, -.08) for k in range(9)]
            tube('Bent oak frame', path, [.18]*5+[.16, .16, .14, .13], OAK, 8, 8)
            if j >= 3:
                a = board(side, 4.12, z, .02)
                b = board(side, 4.12, z-1, .02)
                bar('Gunwale', a, b, .29, .2, ASH, 8, .035)
                if j >= 6 or side == -1:
                    rod('Stanchion', a, a+UP*.6, .074, OAK, 8)
                    rod('Verdigris collar', a+UP*.46, a+UP*.64, .089, OXIDE)
                    if j > 6 or side == -1 and j > 3:
                        rod('Handrail', a+UP*.57, b+UP*.57, .064, BRASS)
                    if j % 4 == 1:
                        orb('Rail acorn', a+UP*.67, (.11, .148, .11), GOLD, sides=8, rings=5)
        for course in range(11):
            y = .38+course*.35
            start = rng.uniform(-6.77, -4.38) if course < 3 or side < 0 else rng.uniform(-4.56, -.45)
            if course in (4, 5, 6, 7):
                start += 1.12
            spans = [(start, 2.36), (2.385, 6.66)]
            if course in (4, 5, 6) and side < 0:
                spans[0] = (-.38, 2.36)
            for a, b in spans:
                grain = tint(rng.choice([OAK, '765647', '916849', '72574B']), rng.uniform(.87, 1.09))
                ends = [rng.uniform(-.24, .24) if a < 0 else 0 for _ in range(8)]
                path = []
                count = max(2, ceil(b-a)+1)
                for k in range(count+1):
                    ring = []
                    for n, (x, h) in enumerate(profile(.072, .166, .022)):
                        z = a+(b-a)*k/count+(ends[n] if k == 0 else 0)
                        ring.append(board(side, y+h, z, .105+x))
                    path.append(ring)
                sweep('Splintered lapstrake', path, grain, 8, side < 0)
                if a < -1:
                    p = board(side, y, a+.19, .176)
                    tube('Split end', [p, board(side, y-.052, a-.16, .16),
                        board(side, y-.091, a-rng.uniform(.29, .68), .176)], [.054, .037, .006], ASH, 8, 5)
                for t in range(ceil(a+.24), floor(b), 2):
                    pos = board(side, y, t, .178)
                    rod('Hardened nail', pos-RIGHT*side*.05, pos+RIGHT*side*.026, .035, BRASS, 4, sides=6)
        for level in (1.2, 3.85):
            path = [board(side, level, -.5+j*.59, .185) for j in range(13)]
            tube('Rubbing strake', path, .104, TAR, 8)
            tube('Capped wale', [p+UP*.058+RIGHT*.057*side for p in path], .048, BRASS)
        for i in range(13):
            at = board(side, rng.uniform(1.3, 3.94), rng.uniform(.02, 6.4), .168)
            for j in range(5):
                s = rng.uniform(.032, .085)
                p = at+V(0, sin(j*2.4)*j*.043, cos(j*2.4)*j*.041)
                rod('Acorn barnacle', p-RIGHT*side*.088, p+RIGHT*side*s, s, 'BCA98B', 4, s*.56, 6)
                rod('Barnacle mouth', p+RIGHT*side*(s-.012), p+RIGHT*side*(s+.009), s*.39, TAR, 4, sides=5)
        # Ragged weed catches beneath the rail bolts. The longest torn strips
        # curl out and stream astern, exposing their paler underside.
        for z, y in [(-3.28, 3.58), (-1.69, 3.56), (-.93, 1.28),
                     (.32, 4.23), (1.73, 3.89), (3.37, 3.64), (5.78, 3.95)]:
            if side > 0 and z < 0:
                continue
            for j in range(7):
                root = board(side, y, z+rng.uniform(-.28, .28), .176)
                h = rng.uniform(.25, 1.44)
                pts, colors, faces, weight = [], [], [], []
                for k in range(10):
                    u = k/9
                    across = .05*(.17+.8*sin(u*pi))*(.8+.27*cos(k*2))
                    axis = V(.46*sin(u*7+j), .056, 1)
                    mid = root+V(side*u*(.239+.144*sin(u*7+j)), -h*u, .098*sin(u*9+j)+.22*u)
                    for i in (-1, 0, 1):
                        pts.append(mid+axis*(i*across)+RIGHT*(side*.023*(i == 0)))
                        colors.append(tint('84954F', .67+.29*u+.21*(i == 0)))
                        weight.append(.49*u)
                    if k:
                        n = 3*k
                        faces.extend(((n-3, n, n+1, n-2), (n-2, n+1, n+2, n-1)))
                mesh('Trailing wrack', pts, faces, colors, 3, True, weight)
        # Riveted chainplates and the hanging bow ring.
        for z in (.48, 3.46, 5.52):
            a = board(side, 3.06, z, .21)
            b = board(side, 4.22, z, .22)
            bar('Chainplate', a, b, .18, .07, OXIDE, 4, .024, RIGHT*side)
            for t in (.09, .77, .94):
                p = a.lerp(b, t)
                rod('Dog bolt', p, p+RIGHT*side*.081, .056, BRASS, sides=7)
            coil('Mooring eye', a+RIGHT*side*.095-UP*.18, side*RIGHT, .202, .047, BRASS, steps=18, sides=6)
            rod('Clevis', a-RIGHT*.153, a+RIGHT*.153, .077, GOLD, sides=9)
    # Sloping gangway through the ripped transom, with a rim on either side.
    foot, sill = V(-.08, -.11, -6.95), hull(0, 1.32, -3.3)
    crossbeam = UP.cross(sill-foot).normalized()
    for sign in (-1, 1):
        d = crossbeam*sign*.91
        bar('Gangway knee', foot+d, sill+d, .17, .29, OAK, 8, .034)
    for k in range(18):
        at = foot.lerp(sill, k/17)
        bar('Tread', at-crossbeam*.895, at+crossbeam*.895, .323, .126, tint(ASH, rng.uniform(.66, 1)), 8)
    for k in range(11):
        x = (k-5)*.314
        bar('Floorboard', hull(x, 1.23, -3.42), hull(x, 1.23, 5.6), .304, .132, OAK, 8)
    for k in range(14):
        x = (k-6.5)*.345
        bar('Aft bulkhead', hull(x, .43, 4.85), hull(x, 3.98, 4.85), .335, .132, TAR, 8, .016, FRONT)
    for x in (-1.43, 0, 1.43):
        p = hull(x, 2.92, 4.66)
        n = rotate(FRONT, pitch)
        rod('Glazed port', p-n*.13, p, .43, DARK, sides=18)
        coil('Porthole', p, n, .413, .066, BRASS, steps=21, sides=6)
        coil('Rebate', p+n*.019, n, .333, .023, OXIDE, steps=18, sides=5)
    fire = V(-1.32, 2.47, .68)
    bar('Signal bracket', fire-UP*.37, board(-1, 1.83, -1.95), .239, .18, OAK)
    from soundings_tools import dock_lantern
    dock_lantern(fire,1.20)
    rigging(hull, board)
    for k in range(14):
        s = (-1)**k
        a = V(s*rng.uniform(1.38, 4.8), .045, rng.uniform(-6.6, -.55))
        b = a+V(s*rng.uniform(.24, 1.36), rng.uniform(-.12, .13), rng.uniform(.66, 2.48))
        bar('Jetsam', a, b, .27, .117, rng.choice([ASH, OAK, TAR]), 8, .03)


def rigging(hull, board):
    def rope(start, end, slack):
        tube('Running rigging', [start.lerp(end, k/16)-UP*(slack*sin(pi*k/16)) for k in range(17)],
             .026, LINE, 8, 6)

    crowns = []
    for level, (step, top, span) in enumerate((
            (hull(-.87, .78, 1.35), V(-3.39, 9.94, 3.08), 3.4),
            (hull(.77, .62, 5.41), V(.37, 8.23, 8.25), 2.94))):
        axis = (top-step).normalized()
        rod('Raked mast', step, top+axis*.37, .271, OAK, 8, .114, 14)
        crowns.append(top)
        shoulder = top-axis*1.08
        yaw = V(.936, .31 if level == 0 else -.28, .269)
        a, b = shoulder-yaw*span, shoulder+yaw*span
        rod('Broken yard', a, b, .11, ASH, 8, .078, 10)
        rod('Crosstree', top-axis*.64, top-axis*.46, .17, BRASS, 4, .47, 12)
        coil('Fighting top', top-axis*.466, axis, .459, .048, TAR, steps=16, sides=6)
        rope(a, top, .26)
        rope(top, b, .28)
        for f in (.43, .66, .82, .95):
            p = step.lerp(top, f)
            for j in range(3):
                coil('Cable seizing', p+axis*.054*j, axis, .285-.15*f, .034,
                     LINE, 8, steps=13, sides=5)
        # The bolt rope still holds separate pleated scraps. Their lower hems
        # taper to irregular points with salt-bleached edges.
        for start, stop, length in ((.016, .289, 1.7), (.435, .76, 2.65), (.79, .97, .81)):
            verts, faces, colors = [], [], []
            n, m = 13, 9
            for i in range(n):
                u = i/(n-1)
                t = start+u*(stop-start)
                drop = length*(.21+.78*abs(sin(u*4.44+level))+.126*cos(i*2.76))
                for j in range(m):
                    v = j/(m-1)
                    sail = a.lerp(b, t)
                    sail += V(-v*.59-.16*v*v, -drop*v, -.37*sin(v*2.7)+v*.109*sin(17*u+3*v))
                    verts.append(sail)
                    colors.append(tint('A2A487', .72+.142*sin(u*17+v*3)+.12*v))
                    k = i*m+j
                    if i*j and not (j>4 and i in (3, 10) or j == 4 and i == 8):
                        faces.append((k-m-1, k-m, k, k-1))
            mesh('Salt-eaten mainsail', verts, faces, colors, 4, True)
            tube('Bolt rope', verts[:m], .012, LINE, 8, 5)
        for sign in (-1, 1):
            root = board(sign, 4.12, .45+level*4)
            rope(top, root, .23)
            rope(shoulder+sign*span*yaw, board(sign, 4.11, 1.48+level*4), .54)
        toe = board(-1 if level == 0 else 1, 4.04, level*3-.35)

        def rung(u, v):
            return toe.lerp(shoulder, v)+V((u-.5)*(1.73-1.35*v)+.41*sin(pi*v), 0, -.46*sin(pi*v))

        for k in range(5):
            tube('Shroud', [rung(k*.25, j/16) for j in range(17)], .026, LINE, 8, 6)
        for k in range(1, 15):
            a, b = rung(.02, k/16), rung(.98, k/16)
            rope(a, b, .051)
    rope(*crowns, 1.73)
    # Broken frames of the second wreck beyond the port sandbar.
    for k in range(8):
        p = V(-7.2+.51*k, -.31, 3.45+.98*k)
        d = V(-1.46, 0, .71)
        tube('Beached rib', [p-d, p, p+d*.78+UP*.79, p+d*1.21+UP*(2.15+.56*cos(4*k))],
             [.212, .172, .147, .111], TAR, 8)
    rod('Snapped spar', (-5.14, -.31, 6.86), (-7.6, 5.12, 7.1), .23, TAR, 8, .114)
    rod('Overturned boom', (-8.95, 3.75, 6.93), (-5.75, 4.51, 7.52), .109, OAK, 8, .093)


def gate(rng):
    # Soundings.Slide uses 32 stations in this exact frame. The upper-right
    # breach is four stones long and a second stone has sunk below the sill.
    tilt, origin = (-12, -12, -18), V(0, 3, 4)
    face = rotate(FRONT, tilt)

    def polar(angle, radius, depth):
        return origin+rotate((radius*cos(angle), radius*sin(angle), depth), tilt)

    def arc(label, a, b, radius, z, half_width, half_depth, bevel, color, material=4, cut=0):
        paths = []
        colors = []
        for k in range(7):
            u = k/6
            local = []
            for n, (r, d) in enumerate(profile(half_width, half_depth, bevel)):
                edge = cut*((k in (0, 6))-.28)*rng.uniform(-1, 1)
                setback = min(.045, half_width*.18) if cut and (k == 0 or k == 6) else 0
                rr = radius+r+edge-setback*copysign(1, r)
                local.append(polar(a+(b-a)*u+edge*.063, rr, z+d+edge-setback*copysign(1, d)))
                colors.append(tint(color, (.87 if k in (0, 6) else 1)*(.81 if n in (1, 2) else 1.09)))
            paths.append(local)
        # radial x depth points towards decreasing azimuth.
        sweep(label, paths, colors, material, True)

    for j in range(32):
        if j in (6, 7, 8, 9, 21):
            continue
        t = j*pi/16
        a, b = t-.0958, t+.0958
        ashlar = tint('596570', rng.uniform(.87, 1.16))
        arc('Keyed voussoir', a, b, 4.21, 0, .742, .869, .116, ashlar, 1, .078)
        for s in (-1, 1):
            arc('Chiselled return', a+.0005, b-.0005, 4.21+s*.655, -.044,
                .122, 1.004, .052, tint(ashlar, 1.1), 1, .027)
            # Dark undercut and two separately fitted bronze fillets.
            r = 4.21+s*.288
            arc('Inlay mortise', a, b, r, -.877, .118, .064, .021, '26393C')
            if j in (5, 10, 16, 28) and s == -1:
                b_cut = t+.012
            else:
                b_cut = b
            arc('Oxidised bronze fillet', a+.002, b_cut, r, -.963,
                .075, .039, .019, rng.choice((BRASS, 'BC914F', 'CAA362', '789377')))
            p = polar(a+.031, r, -1.004)
            rod('Inlay peg', p-face*.033, p+face*.029, .036, GOLD, sides=7)
        if j % 2 == 0:
            # Interrupted radial count marks survive in pairs around the rim.
            for sign in (-1, 1):
                x = polar(t+sign*.023, 4.12, -.945)
                y = polar(t+sign*.008, 4.26, -.945)
                bar('Carved bearing', x, y, .044, .048, OXIDE, 4, .009, face)
        if j in (5, 10):
            for k in range(8):
                p = polar(t+(.089 if j == 5 else -.089), 3.82+.116*k, rng.uniform(-.73, .49))
                stone('Fracture', p, (.117, .175, .29), ashlar, (12*k, 45, 21))

    # Eight-point rose cast in two different alloys with a raised spine.
    medallion = polar(11*pi/16, 4.21, -1.058)
    x, y = rotate(RIGHT, tilt), rotate(UP, tilt)
    rod('Armorial recess', medallion-face*.18, medallion+face*.062, .773, '263C4B', sides=48)
    for radius, tube_r, color in ((.77, .046, BRASS), (.714, .018, GOLD), (.445, .011, OXIDE)):
        coil('Engraved bezel', medallion+face*.062, face, radius, tube_r, color, steps=48)
    for j in range(8):
        angle = pi*j/4
        radial, tangent = x*cos(angle)+y*sin(angle), y*cos(angle)-x*sin(angle)
        p = medallion+face*.072
        tip = p+radial*(.663 if j % 2 == 0 else .427)
        at = p+radial*.127
        l, r = at-tangent*.06, at+tangent*.06
        a = p+face*.153
        # Local front is -Z, so reverse the disc's XY winding.
        mesh('Rose ray', [p, l, tip, r, a], [(0, 1, 2, 3), (0, 4, 1), (1, 4, 2),
             (2, 4, 3), (3, 4, 0)], [BRASS, 'FFCE71', GOLD, BRASS, 'FFF1B0'], 4, False)
    orb('Rose boss', medallion+face*.184, (.089, .089, .089), GOLD, sides=12, rings=6)

    # Fallen courses and fragmented guidance track. Never obstruct the centre.
    for side in (-1, 1):
        for i in range(5):
            at = V(side*(4.76+.67*i), .26+i*.37, 4.8+side*1.1)
            box('Buttress course', at, (3.18, 1.11, 2.63), tint('57606A', .92+i*.034),
                1, .132, (7, 11*i, side*19))
        for j in range(9):
            p = V(side*(1.85+.13*sin(j*.64)), .029, -3.8+1.43*j)
            if j in (2, 5) and side > 0:
                continue
            box('Buried guide stone', p-UP*.16, (.47, .396, 1.36), '566370', 1, .071, (3*sin(j), j-6, 4))
            bar('Bronze guide', p+V(.003, .059, -.61), p+V(-.013, .058, .63), .103, .072, BRASS, 4, .012)
        for k in range(6):
            p = V(side*rng.uniform(3.11, 5.7), .127, rng.uniform(-2.5, 2.53))
            q = (rng.uniform(-14, 13), rng.uniform(-36, 48), side*rng.uniform(7, 36))
            box('Displaced jamb', p, (1.37, .82, 1.66), '636974', 1, .081, q)
            box('Verde strap', p+rotate((0, .383, 0), q), (.19, .116, 1.56), OXIDE, 4, .026, q)
    shrine = V(-2.95, 1.12, 1.6)
    stone('Votive stone', shrine+V(0, -.59, .45), (.85, .97, .67), '566067', (13, -8, 16))
    rod('Socket', shrine-FRONT*.44, shrine, .253, DARK, sides=12)
    coil('Votive bezel', shrine, FRONT, .201, .058, BRASS, steps=19)
    orb('Sunstone', shrine, (.162, .162, .109), LENS, 5)


def lander(rng):
    core = V(.4, 1.97, 3)
    yellow, honey, rust = '946A42', 'CC924C', '46352C'

    def bolts(center, normal, radius, size, count, material=STEEL):
        x, y, n = axis_frame(normal)
        for i in range(count):
            p = center+radius*(cos(tau*i/count)*x+sin(tau*i/count)*y)
            rod('Hex head', p-size*n, p+size*n, size, material, sides=6)

    # Spun pressure bell. A rolled flange joins the lower hemisphere to a
    # field of individual pressed panels with narrow steel seams.
    lathe = [(-.87, .34), (-.815, .52), (-.67, .704), (-.42, .84),
             (-.24, .889), (.036, .919), (.118, .936), (.42, .906),
             (.601, .838), (.7, .75), (.785, .618), (.86, .412)]

    def skin(a, y, r):
        return core+V(sin(a)*r, y, -cos(a)*r)

    rings = [[skin(i*tau/48, y, r) for i in range(48)] for y, r in lathe]
    sweep('Bell casting', rings, rust, 4, True, True)
    for j in range(16):
        a, b = (j-.5)*pi/8+.005, (j+.5)*pi/8-.005
        for bottom, top in ((0, 5), (5, len(lathe)-1)):
            verts, faces, colors = [], [], []
            shade = rng.uniform(.9, 1.12)
            for k in range(bottom, top+1):
                y, radius = lathe[k]
                for i in range(6):
                    angle = a+(b-a)*i/5
                    lip = (.006 if i in (0, 5) else .017)
                    verts.append(skin(angle, y, radius+lip))
                    hue = yellow if k > 1 else BRASS
                    value = (.7 if i in (0, 5) else 1)*(.87+.15*y)
                    colors.append(tint(hue, value*shade*rng.uniform(.93, 1.09)))
                    n = len(verts)-1
                    if k > bottom and i:
                        faces.append((n-7, n-1, n, n-6))
            mesh('Hammered brass petal', verts, faces, colors, 4, True)
        for i in range(5):
            # Corrosion flakes conform to the curved pressing at either side
            # of a seam. Give each an irregular, darker rolled edge.
            angle = a+rng.uniform(.046, .31)
            k = rng.choice((3, 4, 6, 7))
            y, radius = lathe[k]
            r = rng.uniform(.013, .051)
            base = rng.choice((OXIDE, rust, IRON))
            verts, colors, faces = [skin(angle, y, radius+.023)], [base], []
            for n in range(9):
                th = tau*n/9
                u = rng.uniform(.58, 1.18)*r
                dy = .66*u*sin(th)
                h, rr = lathe[k+(1 if dy > 0 else -1)]
                depth = radius+(rr-radius)*dy/(h-y)
                verts.append(skin(angle+u*cos(th), y+dy, depth+.021))
                colors.append(tint(base, rng.uniform(.55, .85)))
                faces.append((0, 1+(n+1)%9, n+1))
            mesh('Flaked enamel', verts, faces, colors, 4, True)
    for h, r, gauge, col in [(-.83, .51, .048, BRASS), (-.765, .611, .032, STEEL),
                              (.035, .951, .068, IRON), (.079, .97, .025, BRASS),
                              (.661, .796, .023, honey), (.855, .435, .033, BRASS)]:
        coil('Rolled flange', core+UP*h, UP, r, gauge, col, steps=40, sides=7)
    bolts(core+UP*.071, UP, .976, .032, 20, GOLD)
    # The forward sight has a stepped, recessed optical well, a dark convex
    # lens, two reflection crescents and an indexed retaining ring.
    sight = core+V(0, .407, -.967)
    rod('Viewport collar', sight-FRONT*.221, sight, .373, BRASS, 4, .321, 32)
    rod('Viewport well', sight-FRONT*.013, sight+FRONT*.042, .291, IRON, sides=32)
    coil('Sight guard', sight+FRONT*.021, FRONT, .297, .044, honey, steps=32)
    bolts(sight+FRONT*.058, FRONT, .298, .018, 12)
    orb('Bathyscope', sight+FRONT*.038, (.25, .25, .128), '0A2534', 4, sides=28, rings=12)
    for r, offset in ((.19, .125), (.143, .145)):
        points = [sight+V(r*cos(a), r*sin(a), -offset) for a in [1.22+j*.11 for j in range(10)]]
        tube('Lens reflection', points, [.003+.009*sin(pi*j/9) for j in range(10)], '82BBC7', 4, 5)

    # Twin cones in Seafloor.Illumination start on the glass, rather than
    # at the pivot of each removable pressure housing.
    for s in (-1, 1):
        lens = V(.4+s*.62, 1.87, 2.29)
        aim = V(s*.66, -1.74, -2.1).normalized()
        rod('Sealed beam', lens-aim*.347, lens, .263, IRON, 4, .203, 16)
        for h, r, col in ((-.215, .25, STEEL), (-.103, .23, BRASS), (-.038, .219, honey)):
            coil('Heat fin', lens+h*aim, aim, r, .031, col, steps=18, sides=6)
        rod('Amber glass', lens-aim*.022, lens+aim*.047, .189, LENS, 5, .146, 20)
        rod('Filament reflector', lens+aim*.03, lens+aim*.058, .125, HOT, 5, .096, 16)
        for k in range(3):
            axis = RIGHT*s
            tray = core+V(s*(.975+k*.041), .026, .091)
            case = (DARK, BRASS, IRON)[k]
            box('Pressure case', tray, (.314, .864-.08*k, .797-.096*k), case, 4, .054)
        for j in range(5):
            p = tray+axis*.167+UP*(.184-j*.095)
            bar('Louvre', p-FRONT*.204, p+FRONT*.204, .054, .042, STEEL, 4, .014, axis)
        for i in (-1, 1):
            x = core+V(s*1.064, -.434, i*.305+.083)
            tube('Equipment strap', [x+axis*.081, x+axis*.172+UP*.108, x+axis*.172+UP*.728,
                 x+axis*.091+UP*.927, x-axis*.237+UP*.927], .042, BRASS, 4, 7)
            tube('Armoured cable', [x, x-UP*.179-axis*.071, x-UP*.146-axis*.269,
                 x-UP*.079-axis*.44], .037, DARK, sides=7)
            rod('Cable gland', x-UP*.071, x+UP*.03, .065, STEEL, sides=8)
        grab = core+V(s*.752, .462, .167)
        tube('Handling eye', [grab-FRONT*.227, grab-FRONT*.212+UP*.286,
             grab-FRONT*.152+UP*.361, grab+FRONT*.136+UP*.361,
             grab+FRONT*.214+UP*.297, grab+FRONT*.214], .046, STEEL)

    # Articulated outriggers with chrome pistons, hydraulic return lines and
    # a swivelling foot seated into the sediment.
    for i in range(3):
        angle = i*tau/3+1.51
        radial = V(cos(angle), 0, sin(angle))
        tangent = radial.cross(UP)
        mount = core+radial*.818-UP*.301
        foot = core+radial*2.29-UP*1.921
        ankle = foot+UP*.166
        rod('Foot pad', foot-UP*.114, foot+UP*.063, .345, IRON, 4, .31, 18)
        rod('Pad cap', foot+UP*.062, ankle, .308, BRASS, 4, .203, 18)
        bolts(foot+UP*.115, UP, .265, .025, 8)
        orb('Spherical ankle', ankle, (.141, .134, .141), DARK, sides=12, rings=7)
        axis = (mount-ankle).normalized()
        elbow = ankle.lerp(mount, .518)
        rod('Stainless piston', ankle, elbow, .07, STEEL, sides=12)
        rod('Hydraulic cylinder', elbow-axis*.116, mount, .116, yellow, 4, .144, 14)
        for h, r in ((.097, .091), (.436, .132), (.52, .132), (.899, .143)):
            p = ankle.lerp(mount, h)
            rod('Piston seal', p-axis*.037, p+axis*.037, r, IRON, sides=12)
        rod('Hip axle', mount-tangent*.184, mount+tangent*.184, .193, IRON, sides=14)
        for s in (-1, 1):
            p = mount+s*tangent*.181
            rod('Pivot nut', p-tangent*.036, p+tangent*.036, .094, GOLD, sides=6)
        rod('Trailing link', ankle+axis*.28, core-UP*.728+radial*.45, .049, BRASS, sides=8)
        pts = [mount-axis*.157, mount-axis*.33+radial*.102+tangent*.13,
               elbow+radial*.122+tangent*.16, elbow-tangent*.066, elbow-axis*.18]
        tube('Return line', pts, .032, DARK, sides=7)
    # Service hatch, umbilical, directional aerial and the live pulse at 4.31 m.
    for h, radius, col in ((.86, .469, IRON), (.925, .39, honey), (1, .278, BRASS), (1.05, .213, STEEL)):
        rod('Access cap', core+UP*(h-.052), core+UP*(h+.032), radius, col, 4, radius*.91, 24)
    bolts(core+UP*.903, UP, .416, .022, 12)
    high = V(.4, 4.31, 3)
    rod('Antenna base', core+UP*1.075, core+UP*1.47, .106, IRON, 4, .081, 12)
    rod('Telemetry aerial', core+UP*1.44, high, .043, STEEL, 4, .033)
    for k in range(5):
        p = core+UP*(1.31+.065*k)
        coil('Insulator', p, UP, .098, .033, BRASS, steps=16, sides=6)
    rod('Transponder socket', high-UP*.222, high, .104, DARK, 4, .137, 12)
    orb('Telemetry beacon', high, (.116, .157, .116), LENS, 5, sides=12, rings=8)
    side = core+V(-.833, .505, .18)
    rod('Pressure sampler', side-UP*.149, side+UP*.757, .068, BRASS, sides=10)
    for t in (.434, .611):
        rod('Sampling head', side+UP*t, side+UP*(t+.133), .114, IRON, sides=10)
    rod('Probe', side+UP*.726, side+UP*.988, .026, STEEL, sides=8)
    # A weathered shelf fades out along the open side of the trench.
    for j in range(8):
        pos = V(-2.66+.81*j, -.34+.079*sin(j), 3.51+.46*sin(2*j))
        stone('Ledge', pos, (1.177, .498, 1.31), '625F58', (4, j*16, 7))
    for i in range(3):
        a = core+V(.83, -.202, .31+.121*i)
        b = V(3.7+.08*i, .042, 5.23+.116*i)
        tube('Abandoned umbilical', [a, a+V(.59, -.14, .19), a+V(.631, -.51, .54),
             V(2.1, .083, 3.811+i*.161), V(2.76, .048, 3.89+i*.131), b],
             .024, (TAR, OXIDE, BRASS)[i], 4, 6)


def escarpment(site):
    """The swimmer can pass down the open fault to the cache between the two walls."""
    rng=random.Random(8791+site)
    for side in (-1,1):
        for j in range(4):
            z=7+j*4
            x=side*(9+.91*sin(j*1.1))
            h=(8 if site==7 else 12)+2*j+3.4*side*sin(2.3*j)
            skew=V(.067*side,.0,-.042)
            phase=rng.random()*tau
            shade=rng.choice(('385267','384956','446072','4d636c'))
            for k in range(3):
                w=rng.uniform(1.61,2.44)
                o=V(x+side*(.78*k-.22),-.49,z+.77*k)
                if k==2:
                    o.x+=side*.27
                    o.z+=1.22
                wall=h*rng.uniform(.64,1.06)
                rows,colors=[],[]
                for n in range(35):
                    t=n/34
                    # Local fractures cut obliquely across the windward wall.
                    foot=o+(UP+skew)*wall*t
                    lip=(.093*sin(2*n+phase)+.058*sin(n*1.4+phase))
                    ledge=1+.87*lip-.18*t
                    gain=.78+lip*1.17+.115*t
                    row=[]
                    for l in range(16):
                        a=l*tau/16
                        r=ledge*(1+.13*sin(3*a+phase)+.096*sin(7*a+phase))
                        r*=rng.uniform(.953,1.05)
                        p=foot+V(r*w*cos(a),side*.57*cos(a)+.14*sin(4*a+n),r*3.46*sin(a))
                        row.append(p)
                        colors.append(tint(shade,gain+.07*cos(a)))
                    rows.append(row)
                sweep('Fault scarp',rows,colors,1,True,True)
                for step in (5,14,23,31):
                    point=rows[step][8 if side>0 else 0]
                    if k==0:
                        stone('Overhang at the split',point+RIGHT*side*.63,
                              (1.23,.34,2.14),'496473',(6,7,side*11))
                    if site!=8 or k==2:continue
                    for m in range(7):
                        p=point+V(-side*.21,.27+.067*sin(m+step),.91-m*.18)
                        r=rng.uniform(.024,.087)
                        orb('Blue cold seep',p,(r,r,r*1.6),'4da4bb',5,sides=7,rings=4)


def build(id):
    rng = random.Random(5117*id)
    {3:wreck, 7:gate, 8:lander}[id](rng)
    landscape(id, rng)
    if id in (7,8):escarpment(id)
