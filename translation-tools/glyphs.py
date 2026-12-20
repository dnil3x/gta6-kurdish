# render PUA glyphs of a font from the gfx lib to a labelled sheet
import os,struct,sys
from PIL import Image,ImageDraw,ImageFont
b=open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','mod','data.rpf','data','ui','scaleform','scaleform_fontlib.rpf','gfxfontlib_efigs'),'rb').read()
class Bits:
    def __init__(s,d,p): s.d=d;s.p=p*8
    def u(s,n):
        v=0
        for _ in range(n): v=v<<1|(s.d[s.p>>3]>>(7-(s.p&7))&1);s.p+=1
        return v
    def s(s,n):
        v=s.u(n);return v-(1<<n) if n and v>>(n-1) else v
def fonts():
    nb=b[8]>>3;p=8+(5+nb*4+7)//8+4
    while p<len(b):
        h=struct.unpack_from('<H',b,p)[0];p+=2;code=h>>6;l=h&63
        if l==63:l=struct.unpack_from('<I',b,p)[0];p+=4
        if code==75: yield b[p:p+l]
        p+=l
        if code==0:break
def parse(d):
    fid,fl,lang,nl=struct.unpack_from('<HBBB',d,0);name=d[5:5+nl].rstrip(b'\0').decode();o=5+nl;n=struct.unpack_from('<H',d,o)[0];o+=2
    w=4 if fl&8 else 2;f='<%d%s'%(n+1,'I' if w==4 else 'H')
    off=struct.unpack_from(f,d,o);co=off[n]
    codes=struct.unpack_from('<%dH'%n,d,o+co);q=o+co+2*n
    asc,desc,lead=struct.unpack_from('<HHh',d,q);q+=6
    adv=struct.unpack_from('<%dh'%n,d,q) if fl&0x80 else ()
    return name,codes,[o+x for x in off],adv,(asc,desc,lead),d
def shape(d,p):
    r=Bits(d,p);fb=r.u(4);lb=r.u(4);x=y=0;cs=[];c=[]
    while 1:
        if r.u(1)==0:
            f=r.u(5)
            if f==0:break
            if f&1:
                n=r.u(5);x=r.s(n);y=r.s(n)
                if c:cs.append(c)
                c=[(x,y)]
            if f&2:r.u(fb)
            if f&4:r.u(fb)
            if f&8:r.u(lb)
        elif r.u(1):
            n=r.u(4)+2
            if r.u(1): x+=r.s(n);y+=r.s(n)
            elif r.u(1): y+=r.s(n)
            else: x+=r.s(n)
            c.append((x,y))
        else:
            n=r.u(4)+2;cx=x+r.s(n);cy=y+r.s(n);ax=cx+r.s(n);ay=cy+r.s(n)
            for t in(.25,.5,.75,1): c.append(((1-t)**2*x+2*t*(1-t)*cx+t*t*ax,(1-t)**2*y+2*t*(1-t)*cy+t*t*ay))
            x,y=ax,ay
    if c:cs.append(c)
    return cs
if __name__=='__main__':
    from PIL import ImageChops
    F=[parse(x) for x in fonts()]
    nm=sys.argv[1];f=[x for x in F if x[0]==nm][0];name,codes,off,adv,met,d=f
    pu=[i for i,c in enumerate(codes) if 0xe000<=c<0xe100]
    print(name,met,len(pu),hex(codes[pu[0]]),hex(codes[pu[-1]]))
    W=14;cell=100;im=Image.new('L',(W*cell,(len(pu)+W-1)//W*cell),255);dr=ImageDraw.Draw(im);ft=ImageFont.truetype('arial.ttf',13)
    for k,i in enumerate(pu):
        ox,oy=k%W*cell,k//W*cell;sc=45/20480
        m=Image.new('1',im.size,0)
        for c in shape(d,off[i]):
            if len(c)>2:
                t=Image.new('1',im.size,0);ImageDraw.Draw(t).polygon([(ox+25+x*sc,oy+62+y*sc) for x,y in c],fill=1);m=ImageChops.logical_xor(m,t)
        im.paste(0,mask=m);dr.rectangle((ox,oy,ox+cell,oy+cell),outline=180);dr.text((ox+3,oy+2),'%02X %d'%(codes[i]&255,adv[i]),fill=90,font=ft)
    im.save(sys.argv[2])
