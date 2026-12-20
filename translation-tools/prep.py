import json,glob,re,os,collections
TAG=re.compile(r'~[^~]*~')
def skip(s):
    b=re.sub(r'<[^>]*>','',TAG.sub(' ',s)).strip()
    if not re.search(r'[A-Za-z]{2}',b): return True
    return all(re.fullmatch(r'[@#]\S+|\S*(www\.|\.com|\.org|\.net|\.gov)\S*|\S*_\S*|[\d\W]+|[A-Z0-9]*\d[A-Z0-9]*',w) for w in b.split())
seen={};chunks=[];skipped=[]
files=sorted(glob.glob('en_story/**/*.json',recursive=True))+sorted(glob.glob('en_final/**/*.json',recursive=True))
cur=[];cl=0;ct=None
def flush():
    global cur,cl
    if cur: chunks.append({'table':ct,'ids':cur})
    cur=[];cl=0
strings=[]
for f in files:
    t=os.path.basename(f)[:-5]
    for k,v in json.load(open(f,encoding='utf-8')).items():
        if v in seen: continue
        i=seen[v]=len(strings);strings.append(v)
        if skip(v): skipped.append(i);continue
        if cur and (len(cur)>=80 or cl+len(v)>7000): flush()
        ct=ct if cur else t
        cur.append(i);cl+=len(v)
    if len(cur)>=40: flush()
flush()
json.dump(strings,open('strings.json','w',encoding='utf-8'),ensure_ascii=False)
json.dump(chunks,open('chunks.json','w'))
print(len(strings),'unique;',len(skipped),'kept as is;',len(chunks),'requests;',sum(len(c['ids']) for c in chunks),'lines')
import random;random.seed(3);print([strings[i] for i in random.sample(skipped,40)])
