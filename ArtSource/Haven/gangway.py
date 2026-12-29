"""Blender 5.3, --background --factory-startup --python ArtSource/Haven/harbor.py -- --gangways.

Hinge at the lip of the wharf. Local -Y runs out to sea, Z is up, in metres.
The two profiles are also the smooth walking planes in CoopSession.HarborDock.
"""
from nacre import *
from veranda import binding, hawser, lanterns


def gangway(skiff):
    # The workboats have an opening amidships. On Tidefin and Crownfin a
    # folding tail runs down the inside of the gunwale between the thwarts.
    top = Z * .15
    toe = -Y * 2.22 - Z * (.488 if skiff else .86)

    def boards(a, b, count, wide):
        u = (b - a).normalized()
        normal = u.cross(X)
        step = (b - a).length / count
        # Plank ends tuck under both curbs. Sample along the full span so the
        # AO bake darkens only those joints, leaving the tread open to skylight.
        half, h, bevel = (step-.008)*.5, .041, .0106
        profile = [(-half+bevel,-h), (half-bevel,-h), (half,-h+bevel),
                   (half,h-bevel), (half-bevel,h), (-half+bevel,h),
                   (-half,h-bevel), (-half,-h+bevel)]
        for k in range(count):
            p = a.lerp(b, (k+.5)/count)
            for side in (-1, 1):
                pin = p + X * (wide-.139) * side
                tube([pin-normal*.003, pin+normal*.005, pin+normal*.01],
                     [.026, .026, .019], 11, 8)
            # Same oak/deck rhythm as waterfront(). Only hardware gets brass.
            code = 1 if k%4 else 0
            first = len(kit.body.uv)
            sweep([[p+X*wide*(j/6-1)+u*x+normal*(z-h) for x,z in profile]
                   for j in range(13)], code)
            # The dock maps a 3.7 m board across one strip. Keep that grain
            # scale even on a narrower timber with many more light samples.
            center = (code+.5)*.25
            height = 8*(half-bevel)/3.7
            for index in range(first, len(kit.body.uv)):
                x,y = kit.body.uv[index]
                kit.body.uv[index] = (center+(x-center)*(2*wide/3.7),
                                      .0045+(y-.0045)*height)
            rib = p - u*(step*.38)
            beam(rib-X*(wide-.21), rib+X*(wide-.21), .033, .018, 0, False, up=normal)
        for side in (-1, 1):
            edge = X * side * (wide-.046)
            beam(a+edge, b+edge, .096, .131, 0, True)
            beam(a+edge+normal*.069, b+edge+normal*.069, .062, .017, 1, False)
            edge = X * side * (wide-.139) - normal*.123
            beam(a+edge, b+edge, .122, .102, 3, True)

    boards(top, toe, 7, .808)
    if skiff:
        boards(toe, -Y*3.16-Z*1.198, 4, .601)
    for end in (top, toe):
        for sign in (-1, 1):
            # Hinge knuckles, bronze end caps and a dark washer.
            axis = X * sign
            p = end - Z*.049
            tube([p+axis*d for d in (.33, .35, .779, .788, .827)],
                 [.044, .06, .06, .073, .073], 11, 12)
            tube([p+axis*d for d in (.808, .847, .859)], [.056, .056, .034], 7, 12)
    for side in (-1, 1):
        rail = []
        for t in (.057, .871):
            p = top.lerp(toe, t) + X*side*.751
            tube([p+Z*h for h in (-.073, .12, .27, .48, .61, .664, .805)],
                 [.066, .059, .057, .054, .053, .052, .057], 0, 12)
            for z, r, h, c in ((.045, .075, .097, 11), (.137, .069, .018, 7),
                               (.646, .063, .025, 7), (.768, .067, .04, 11)):
                post(p+Z*z, r, h, c, False, 12)
            binding(p+Z*.685, .059, 2, .017)
            tube([p+Z*h for h in (.807, .817, .842, .849)], [.067, .072, .058, .031], 7, 12)
            rail.append(p+Z*.727)
        hawser(*rail, dip=.112)


def build_gangways():
    for skiff, name in ((True, 'SkiffGangway'), (False, 'WorkGangway')):
        random.seed(7918 + int(skiff))
        lanterns.clear()
        if skiff:
            # Extend the bounce from the two existing lamps on the pier head.
            lanterns.extend((s*1.71, .21, 1.086, 1.03) for s in (-1, 1))
        export(name, lambda: gangway(skiff), 0)
        for ob in bpy.context.selected_objects:
            assert len(ob.data.uv_layers)==3 and ob.data.color_attributes.get('Cove')
