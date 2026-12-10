import io, re, sys
path = sys.argv[1]
new = {
    'MoneyScale': '2000',
    'id_Rocket_RocketType1': '75000000, 0',
    'id_Rocket_RocketType7': '150000000, 0',
    'id_Rocket_RocketType3': '50000000, 15000000',
    'id_Rocket_RocketType4': '90000000, 18000000',
    'id_Rocket_ForCycleMision': '90000000, 0',
    'lv_nuke_small': 'auto, 18400000',
    'lv_nuke_mid': 'auto, 29500000',
    'lv_nuke_large': 'auto, 92000000',
    'lv_chemadvanced': 'auto, 10000000',
}
t = io.open(path, encoding='utf-8-sig').read()
for k, v in new.items():
    t, n = re.subn(r'(?m)^%s = .*$' % re.escape(k), '%s = %s' % (k, v), t)
    print(k, 'updated' if n else 'NOT FOUND')
io.open(path, 'w', encoding='utf-8', newline='\n').write(t)
