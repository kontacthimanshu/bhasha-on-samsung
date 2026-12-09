# Marks tasks complete in specs/001-pxr-air-learning/tasks.md: python scripts/mark.py T001 T002 ...
import re, sys, pathlib
p = pathlib.Path(__file__).resolve().parent.parent / 'specs/001-pxr-air-learning/tasks.md'
s = p.read_text(encoding='utf-8')
for t in sys.argv[1:]:
    s, n = re.subn(r'^- \[ \] ' + t + r' ', '- [X] ' + t + ' ', s, flags=re.M)
    if n != 1: print('not found/already done:', t)
p.write_text(s, encoding='utf-8')
