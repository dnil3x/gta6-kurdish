"""Put the translations into ..\\mod as game tables. usage: python build.py [out_mod_dir]"""
import json,glob,os,re,sys,shutil,collections
H=os.path.dirname(os.path.abspath(__file__));sys.path.insert(0,H)
import glyphs
from shape_ku import shape,normalize,HASKU,TOK
OUT=sys.argv[1] if len(sys.argv)>1 else os.path.join(H,'..','mod')
CFG=json.load(open(os.path.join(H,'wrap.json')))   # line widths in average English letters
F={x[0]:x for x in map(glyphs.parse,glyphs.fonts())}['robin_pro_regular']
W={c:a/20480 for c,a in zip(F[1],F[3])};adv=lambda ch:W.get(ord(ch),.5)
EN=sum(adv(c)*n for c,n in collections.Counter('the quick brown fox jumps over a lazy dog and runs to the car near the old house ').items())/82
S=json.load(open(os.path.join(H,'strings.json'),encoding='utf-8'));T={}
for f in('translated.jsonl','fixed.jsonl'):
    f=os.path.join(H,f)
    if os.path.exists(f):
        for l in open(f,encoding='utf-8'):
            try: i,k=json.loads(l);T[S[i]]=k
            except Exception: pass
# own corrections: fixes\*.tsv  "English<TAB>Sorani"
for f in sorted(glob.glob(os.path.join(H,'..','fixes','*.tsv')),key=os.path.getmtime):
    for l in open(f,encoding='utf-8-sig'):
        a=l.rstrip('\r\n').split('\t')
        if len(a)>=2 and a[0] in T and a[-1].strip(): T[a[0]]=a[-1].strip()
# house style: Sorani "ass" is qn (قن), never the Kurmanji qng (قنگ)
T={k:v.replace('قنگ','قن') for k,v in T.items()}
MAXB=4600;st=collections.Counter();unk=collections.Counter();ok=set(F[1])|{10,13};long=[];cache={}
def conv(en,glob_):
    ku=T.get(en)
    if ku is None: st['english kept']+=1;return en
    key=(en,glob_)
    if key not in cache:
        t=re.sub(r'~[^~]*~','',en);w=CFG['menus'] if glob_ else CFG['dialogue'];n=max(map(len,re.split('~n~|\n',re.sub(r'~(?!n~)[^~]*~','',en))))
        w=max(w,n*1.25) if len(t)<=60 and glob_ else w
        # phone chat bubbles in global.json are narrow: wrap early so the game never re-wraps our visual-order lines
        if glob_==2 and len(t)>40 and '~n~' not in en and '\n' not in en: w=CFG.get('phone',30)
        r=shape(ku,w*EN,adv)
        for c in set(TOK.sub('',r)):
            if ord(c) not in ok: unk[c]+=1
        if len(r.encode())>MAXB: r=shape(ku,0,adv)
        if len(r.encode())>MAXB: long.append(en);r=en
        cache[key]=r
    st['kurdish']+=1;return cache[key]
for src,dst in((os.path.join(H,'english','final'),'data.rpf/data/lang/american_final.rpf'),(os.path.join(H,'english','story'),'pack/story000/story000.rpf/data/lang/american_story000.rpf')):
    d=os.path.join(OUT,dst);shutil.rmtree(d,ignore_errors=True);os.makedirs(d)
    for f in glob.glob(os.path.join(src,'*.json')):
        j=json.load(open(f,encoding='utf-8'));g=(2 if os.path.basename(f)=='global.json' else 1) if os.path.basename(f) in('global.json','settings.json','snapmatic.json') else 0
        n={k:conv(v,g) for k,v in j.items()}
        if n!=j: json.dump(n,open(os.path.join(d,os.path.basename(f)),'w',encoding='utf-8'),ensure_ascii=False,indent=1);st['tables']+=1
print(dict(st),'too long:',len(long));print('letters not in font:',[(c,hex(ord(c)),n) for c,n in unk.most_common(60)])
