#!/bin/bash
# render a contact sheet: sheet.sh <blend> <prefix> [action frame]
/opt/bpyenv/bin/python /tmp/char/render.py -- $1 $2 $3 $4 2>&1 | grep -i "error" | head -5
python3 -c "
from PIL import Image
ims=[Image.open(f'$2_{n}.png') for n in ['front','q','side','back']]+[Image.open('$2_face.png').resize((480,480))]
out=Image.new('RGB',(480*5,720),(255,255,255)); [out.paste(im,(i*480,0)) for i,im in enumerate(ims)]; out.save('$2_all.png')"
