# Puts Light.fx and Surface.fx into the shaders that include them, compiles them and writes the *Shader.cs files.
# usage: compile.py PARTS_FOLDER [name ...]     Called by compile-shaders.sh, which gets the compiler ready.
import re,struct,zlib,base64,subprocess,sys,os
P=sys.argv[1].rstrip('/')+'/'; D=os.path.expanduser('~/fxc/')
# part, file, and for each pass in the file's order which texture slots (bit n = register s<n>) its pixels read
L=[('RealisticBlocks','DeepBlocks',[0x4f,0x4f,0x4f,0x5f]),('MoreBlocks','Shapes',[0x4f,0]),('Meadow','Meadow',[0x200,0x200]),('NewWorlds','Water',[3,2,0]),('RenderDistance','FarLand',[0]),
   ('GlowAndReflections','Air',[0x400,0x800,0x1000,0x1800,0x6800,0x1800,0x1800,0x800,0x1800,0])]
for part,n,masks in L:
    if len(sys.argv)>2 and n not in sys.argv[2:]: continue
    s=open(P+part+'/'+n+'.fx').read()
    s=re.sub(r'#include "(\w+\.fx)"',lambda m:open(P+'RealisticBlocks/'+m[1]).read(),s)
    open(D+'in.fx','w').write(s)
    r=subprocess.run(['bash','-c','cd %s; rm -f o.fxo; wine d3dc.exe com in.fx x fx_2_0 o.fxo'%D],capture_output=True,text=True)
    e=[l for l in r.stderr.replace('\r','').split('\n') if l.strip() and 'X4717' not in l and 'X3571' not in l]
    print(n,'\n'.join(e))
    fx=open(D+'o.fxo','rb').read()
    d=struct.pack('<II',0xBCF00BCF,8+8*len(masks))+b''.join(struct.pack('<II',m<<3,m) for m in masks)+fx
    c=zlib.compressobj(9,zlib.DEFLATED,-15);z=base64.b64encode(c.compress(d)+c.flush()).decode()
    f=P+part+'/'+n+'Shader.cs';t=open(f).read()
    t=re.sub(r'(Code =\s*)(.*?);',lambda m:m[1]+' +\n            '.join('"%s"'%z[i:i+140] for i in range(0,len(z),140))+';',t,flags=re.S)
    t=t.replace('(fxc /T fx_2_0 /O3)','(tools\\compile-shaders.sh)')
    open(f,'w').write(t); print('  ',len(d),'bytes')
