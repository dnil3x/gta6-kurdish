"""Sorani text -> glyph codes of the mod font (U+E000..E0BC), right-to-left laid out for an engine that only draws left-to-right."""
import re
# letter: (isolated, final, medial, initial); None = does not join to the next letter
M={}
def add(ch,iso,fin,med=None,ini=None): M[ch]=(iso,fin,med,ini)
for ch,a in {'ئ':(0x28,0x55,0x54,0x53),'ب':(0x2A,0x59,0x58,0x57),'ت':(0x2C,0x5D,0x5C,0x5B),'ث':(0x2D,0x60,0x5F,0x5E),'ج':(0x2E,0x63,0x62,0x61),
 'ح':(0x2F,0x66,0x65,0x64),'خ':(0x30,0x69,0x68,0x67),'س':(0x35,0x70,0x6F,0x6E),'ش':(0x36,0x73,0x72,0x71),'ص':(0x37,0x76,0x75,0x74),'ض':(0x38,0x79,0x78,0x77),
 'ط':(0x39,0x7C,0x7B,0x7A),'ظ':(0x3A,0x7F,0x7E,0x7D),'ع':(0x3B,0x82,0x81,0x80),'غ':(0x3C,0x85,0x84,0x83),'ف':(0x3D,0x88,0x87,0x86),'ق':(0x3E,0x8B,0x8A,0x89),
 'ک':(0x3F,0x8D,0x8C,0x24),'گ':(0x4C,0xB2,0xB1,0xB0),'ل':(0x40,0x90,0x8F,0x8E),'ڵ':(0xB9,0x02,0x04,0x03),'م':(0x41,0x93,0x92,0x91),'ن':(0x42,0x96,0x95,0x94),
 'ه':(0x43,0x98,0x97,0x47),'ی':(0x45,0x9A,0x9C,0x9B),'ێ':(0xBB,0x05,0x07,0x06),'پ':(0x49,0xAA,0x11,0xA9),'چ':(0x4A,0xAD,0xAC,0xAB),'ڤ':(0x48,0x13,0x12,0x14),
 'ا':(0x29,0x56),'آ':(0x10,0x4F),'أ':(0x25,0x50),'إ':(0x27,0x52),'د':(0x31,0x6A),'ذ':(0x32,0x6B),'ر':(0x33,0x6C),'ڕ':(0xB8,0x01),'ز':(0x34,0x6D),'ژ':(0x4B,0xAE),
 'و':(0x44,0x99),'ۆ':(0xBA,0xBC),'ؤ':(0xB7,0x00),'ە':(0x0A,0x0B),'ة':(0x2B,0x5A)}.items(): add(ch,*a)
LIG={('ل','ا'):(0xA4,0xA5),('ل','آ'):(0x9E,0x9F),('ل','أ'):(0xA0,0xA1),('ل','إ'):(0xA2,0xA3),('ڵ','ا'):(0xB4,0xB5)}
ONE={'ء':0x0F,'،':0x16,'؛':0x21,'؟':0x22,'٪':0x15,'ـ':0xB6}
P=lambda c:chr(0xE000+c)
NORM=str.maketrans({**{a:b for a,b in zip('٠١٢٣٤٥٦٧٨٩۰۱۲۳۴۵۶۷۸۹','01234567890123456789')},'ك':'ک','ي':'ی','ى':'ی','ھ':'ه','ہ':'ه','ې':'ێ','ټ':'ت','ۇ':'و','ۋ':'ڤ','ٱ':'ا','ں':'ن','٬':',','٫':'.','۔':'.','﴿':'(','﴾':')',
 '“':'"','”':'"','„':'"','«':'"','»':'"','’':"'",'‘':"'",'…':'...','—':'-','–':'-','−':'-','\u00a0':' ','\u2028':' ','⏎':' '})
DIA=re.compile('[\u064b-\u065f\u0670\u06d6-\u06d4\u0610-\u061a\u200b\u200d-\u200f\u202a-\u202e\u2060-\u206f\ufeff\ufe0f]' if False else '[\u064b-\u065f\u0670\u0610-\u061a\u200b\u200d\u200e\u200f\u202a-\u202e\u2060-\u206f\ufeff\ufe0f]')
# ZWNJ after ه is the old way to write ە
def normalize(s):
    s=re.sub('ه\u200c','ە',s.translate(NORM));s=DIA.sub('',s)
    s=re.sub('(?<=[ا-ێە])ه(?=[ \\.,!؟،؛:"~)\\]]|$)','ە',s) if False else s
    return s
HASKU=re.compile('[\u0621-\u065f\u066e-\u06d5]')
TOK=re.compile(r'~[A-Z_]+~\d\w*~~|~[^~]*~|<[^<>]{1,40}>')
STYLE=re.compile(r'~(b|s|t|m|o|e|d|c|f|r|g|y|p|h|w|u|tone|Tone|COLOR_[A-Z_]+)~$')
VALUE=re.compile(r'~(\d\w{0,2}\$?|\d\$|a|\$)~$')
NOPRE=re.compile(r'~case_(lower|end)~')
BRK=dict(zip('()[]{}<>',')(][}{><'))
class It:   # one drawn unit
    __slots__=('s','c','st','w')
    def __init__(i,s,c,st,w): i.s=s;i.c=c;i.st=st;i.w=w
def cls(ch):
    if HASKU.match(ch) and ch not in '،؛؟٪': return 'R'
    if ch.isdigit(): return 'EN'
    if ch.isalpha() or ch in '@#_&': return 'L'
    if ch in '+-': return 'ES'
    if ch in ',.:/': return 'CS'
    if ch in '%$€£°٪': return 'ET'
    if ch==' ': return 'WS'
    return 'ON'
def items(txt,style,adv):
    """logical units of one paragraph; style carries over. Returns units, style at the end, resume marks"""
    out=[];marks='';toks=[];p=0
    for m in TOK.finditer(txt):
        toks+=[('c',c) for c in txt[p:m.start()]]+[('t',m[0])];p=m.end()
    toks+=[('c',c) for c in txt[p:]]
    seq=[]
    for k,v in toks:
        if k=='t' and STYLE.match(v): style=None if v=='~s~' or v==style else v
        elif k=='t' and v=='~rp~': marks='~rp~'
        elif k=='t': seq.append((k,v,style))
        else: seq.append((k,v,style))
    n=len(seq);i=0
    joins=lambda j,back: 0<=j<n and seq[j][0]=='c' and (seq[j][1]=='ـ' or (seq[j][1] in M and (not back or M[seq[j][1]][2] is not None)))
    while i<n:
        k,v,st=seq[i]
        if k=='t': out.append(It(v,'EN' if VALUE.match(v) else 'ON',st,0 if v[0]=='<' else 2.2 if 'BLIP' in v or 'INPUT' in v or 'ACTION' in v else 6));i+=1;continue
        if v in M:
            pre=joins(i-1,True);nx=seq[i+1] if i+1<n else None
            if nx and nx[0]=='c' and (v,nx[1]) in LIG: g=P(LIG[v,nx[1]][1 if pre else 0]);i+=2
            else:
                post=M[v][2] is not None and joins(i+1,False);a=M[v];g=P(a[2] if pre and post else a[1] if pre else a[3] if post else a[0]);i+=1
            out.append(It(g,'R',st,adv(g)));continue
        i+=1
        if v=='\u200c': continue
        if v in ONE: g=P(ONE[v]);out.append(It(g,'R' if v=='ـ' else 'ET' if v=='٪' else 'ON',st,adv(g)));continue
        out.append(It(v,cls(v),st,adv(v)))
    return out,style,marks
def reorder(L):
    n=len(L);c=[x.c for x in L]
    for i in range(1,n-1):
        if c[i] in('ES','CS') and c[i-1]==c[i+1]=='EN': c[i]='EN'
    for i in range(n):
        if c[i]=='ET':
            j=i
            while j<n and c[j]=='ET': j+=1
            if (i and c[i-1]=='EN') or (j<n and c[j]=='EN'):
                for k in range(i,j): c[k]='EN'
    last='R'
    for i in range(n):
        if c[i] in 'RL': last=c[i]
        elif c[i]=='EN' and last=='L': c[i]='L'
    i=0
    while i<n:
        if c[i] in('R','L','EN'): i+=1;continue
        j=i
        while j<n and c[j] not in('R','L','EN'): j+=1
        a=c[i-1] if i else 'R';b=c[j] if j<n else 'R'
        for k in range(i,j): c[k]='L' if a==b=='L' else 'R'
        i=j
    res=[];i=n-1
    while i>=0:
        if c[i]=='R': x=L[i];res.append(It(BRK.get(x.s,x.s),x.c,x.st,x.w));i-=1
        else:
            j=i
            while j>=0 and c[j]!='R': j-=1
            res+=L[j+1:i+1];i=j
    return res
def wrap(L,width):
    """split units into lines at spaces"""
    if not width or sum(x.w for x in L)<=width: return [L]
    words=[[]]
    for x in L:
        if x.c=='WS': words.append([])
        else: words[-1].append(x)
    words=[w for w in words if w];W=[sum(x.w for x in w) for w in words]
    total=sum(W)+.5*(len(W)-1);nl=max(1,-int(-total//width));tgt=min(width,total/nl*1.12)   # balanced lines
    def pack(t):
        lines=[];cur=[];cw=0
        for w,ww in zip(words,W):
            if cur and cw+.5+ww>t: lines.append(cur);cur=[];cw=0
            if cur: cur=cur+[It(' ','WS',cur[-1].st if cur[-1].st==w[0].st else None,.5)];cw+=.5
            cur=cur+w;cw+=ww
        return lines+[cur] if cur else lines
    best=pack(width);b=pack(tgt)
    return b if len(b)==len(best) else best
def shape(s,width,adv):
    """full game string -> game string"""
    s=normalize(s)
    if not HASKU.search(TOK.sub('',s)): return s.translate(str.maketrans('؟،؛٪','?,;%'))
    s=NOPRE.sub('',s.replace('~case_lower~s~case_end~',''));tog='~s~' not in s;style=cur=None;res=[]
    m=re.match(r'(~[^~]*~)(?=~sl:)',s)
    if m and STYLE.match(m[1]) and m[1]!='~s~': res.append(m[1]);style=cur=m[1];s=s[m.end():]
    for seg in re.split(r'(~(?:sl|lr):[^~]*~)',s):
        if re.match(r'~(sl|lr):',seg): res.append(seg);continue
        paras=re.split(r'(~n~|\r?\n)',seg);out=[]
        for p in paras:
            if p=='~n~' or p.strip('\r')=='\n': out.append('~n~' if p=='~n~' else p);continue
            L,style,mk=items(p,style,adv)
            while L and L[0].c=='WS': L.pop(0)
            while L and L[-1].c=='WS': L.pop()
            ls=[]
            for ln in wrap(L,width):
                o=mk;mk=''
                V=reorder(ln) if any(x.c=='R' for x in ln) else ln
                for x in V:
                    if x.st!=cur and x.s!=' ':
                        if x.st is None or (cur and not x.st): o+=cur if tog or cur.lower()=='~tone~' else '~s~'
                        else:
                            if cur and (tog or cur.lower()=='~tone~'): pass
                            o+=x.st
                        cur=x.st
                    o+=x.s
                ls.append(o)
            out.append('~n~'.join(ls))
            if cur and style is None: out.append(cur if tog or cur.lower()=='~tone~' else '~s~');cur=None   # close before the next line or segment
        res.append(''.join(out))
    return ''.join(res)
