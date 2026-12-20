import json,re,collections
S=json.load(open('strings.json',encoding='utf-8'));T={}
for f in('translated.jsonl','fixed.jsonl'):
    try:
        for l in open(f,encoding='utf-8'):
            try: i,k=json.loads(l);T[i]=k
            except Exception: pass
    except FileNotFoundError: pass
C=json.load(open('chunks.json'));need=[i for c in C for i in c['ids']]
tag=lambda s:re.sub(r'~[A-Z_]+~\d\w*~~|~[^~]*~|<[^>]*>|[@#]\S+|\S+\.(?:com|net|org)\S*',' ',s)
KU='[ء-ٟٮ-ە]';bad=collections.defaultdict(list)
for i in need:
    if i not in T: bad['missing'].append(i);continue
    e,k=S[i],T[i];b=tag(k);te=tag(e)
    if re.search(KU+'[a-z]{1,}|(?<![A-Za-z\\u00c0-\\u00ff])[a-z]{2,}'+KU,b): bad['glued'].append(i);continue
    if re.search('[Ѐ-ӿ぀-鿿가-힯ऀ-෿]',b): bad['other script'].append(i);continue
    low=[w for w in re.findall(r"[A-Za-zÀ-ÿ][A-Za-zÀ-ÿ']{2,}",b) if w.islower()]
    if low and (len(low)>1 or not re.search(KU,b)): bad['english left'].append(i);continue
    if not re.search(KU,b) and re.search(r"\b[a-z]{3,}",te) and len(te.split())>2: bad['not translated'].append(i);continue
    if len(te)>25 and len(b)<len(te)*.2: bad['too short'].append(i)
    elif len(b)>60 and len(b)>len(te)*3: bad['too long'].append(i)
if __name__=='__main__':
    print(len(T),'translated of',len(need),{k:len(v) for k,v in bad.items()})
    for k,v in bad.items():
        for i in v[:5]: print(k,'|',S[i][:110],'|',T.get(i,'')[:110])
