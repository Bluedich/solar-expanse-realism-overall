# Extract named sprites from a Unity asset file: python extract.py <assets file> <name,name,...> <out dir>
import UnityPy, sys, os
names = set(sys.argv[2].split(','))
env = UnityPy.load(sys.argv[1])
os.makedirs(sys.argv[3], exist_ok=True)
for obj in env.objects:
    if obj.type.name in ('Sprite',):
        d = obj.read()
        n = d.m_Name
        if n.lower() in names:
            try:
                img = d.image
                img.save(sys.argv[3]+'/%s_%dx%d.png' % (n, img.width, img.height))
                print('saved', n, img.size)
            except Exception as e:
                print('fail', n, e)
