# Prints the installed Solar Expanse version, Steam build and branch, to compare with "Game version" in CLAUDE.md.
#   python tools/game_version.py
# Version: the game's Application.version string in Solar Expanse_Data\globalgamemanagers.
# Build, branch, install date: Steam's appmanifest_1369700.acf (buildid, BetaKey, lastupdated).
import os, re, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.normpath(os.path.join(HERE, '..', '..'))                     # ...\common\Solar Expanse
MANIFEST = os.path.normpath(os.path.join(GAME, '..', '..', 'appmanifest_1369700.acf'))

data = open(os.path.join(GAME, 'Solar Expanse_Data', 'globalgamemanagers'), 'rb').read()
m = re.search(rb'(\d+\.\d+\.\d+(?:\.\d+)*(?: [A-Z]+)?)\x00', data[data.find(b'1.0\x00'):] if b'1.0\x00' in data else data)
version = m.group(1).decode() if m else 'unknown'

try:
    acf = open(MANIFEST, encoding='utf-8').read()
except OSError:
    sys.exit('Steam manifest not found: ' + MANIFEST)
def field(name, text=acf):
    m = re.search(r'"%s"\s+"([^"]*)"' % name, text)
    return m.group(1) if m else '?'
def block(name):
    m = re.search(r'"%s"\s*\{([^}]*)\}' % name, acf)
    return m.group(1) if m else ''
updated = field('lastupdated')
when = time.strftime('%Y-%m-%d %H:%M', time.localtime(int(updated))) if updated.isdigit() else '?'

print('version   %s' % version)
print('buildid   %s' % field('buildid'))
print('branch    selected %s, installed %s' % (field('BetaKey', block('UserConfig')), field('BetaKey', block('MountedConfig'))))
print('updated   %s' % when)
