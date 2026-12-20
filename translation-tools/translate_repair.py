"""Translate GTA VI strings to Sorani with Gemini 3.8 Flash (flex = half price). Resumable.
usage: GK=<key> python translate.py [max_requests] [workers] [budget_usd]"""
import json,re,os,sys,time,threading,collections,urllib.request,urllib.error
from concurrent.futures import ThreadPoolExecutor
H=os.path.dirname(os.path.abspath(__file__))
P=lambda n:os.path.join(H,n)
MODEL='gemini-3.8-flash';PIN,POUT=.375,1.875
LIM=int(sys.argv[1]) if len(sys.argv)>1 else 0
WORK=int(sys.argv[2]) if len(sys.argv)>2 else 8
BUDGET=float(sys.argv[3]) if len(sys.argv)>3 else 40
KEY=os.environ['GK']
S=json.load(open(P('strings.json'),encoding='utf-8'));C=json.load(open(P(os.environ.get('CHUNKS','chunks.json'))))
SYS="""You are a native Sorani Kurdish (Central Kurdish, Arabic script) game localizer. Translate GTA VI text from American English to Sorani as people really speak it in Slemani and Hewler.

STYLE
- Translate the meaning, never word by word. Slang, idioms and jokes become what a Kurd would really say ("nice wheels" = nice car, "man/bro/dude" = برا / کاکە / کوڕە, "honey/baby" = گیانەکەم).
- This is an adult crime satire. Keep insults, swearing and sexual language exactly as strong as the English. Do not soften, censor or explain.
- Dialogue is short, natural and spoken. Menu, HUD and item text is short and clear. Mission instructions are direct orders.
- Use only correct Sorani spelling (ە ێ ۆ ڕ ڵ ڤ گ چ پ ژ ی ک). No Kurmanji, no Persian words like نیست, no Arabic sentences, no diacritics.

FIXED RULES
- Keep names of people, places, brands, gangs, cars and weapons in Latin letters exactly as written (Jason, Lucia, Vice City, Leonida). Translate every other English word; leave no English words behind.
- Spanish words mixed in English dialogue: translate them too. A line that starts with "In Spanish:" starts with "بە ئیسپانی:"; treat other languages the same way.
- Copy every ~...~ code, <...> code, {..}, %s, @handle, #hashtag and URL exactly, same count, placed where it belongs in the Kurdish sentence. ~S~ marks the start of a subtitle segment: keep all ~S~ in order and put the matching part of the translation after each one. ~n~ and ⏎ are line breaks.
- Digits stay 0-9, same numbers. Punctuation: ، ؛ ؟ . ! ...
- Sounds (Ugh, Hmm, Ow, Baow) are written in Kurdish letters.

"""+os.environ.get("NOTE","")+"""FORMAT
Input lines are: number|English text. Output exactly one line per input line: number|Sorani text. Same numbers, same order, nothing else."""
SL=re.compile(r'~sl:[^~]*~');TAG=re.compile(r'~[^~]*~');CODE=re.compile(r'\{\d+\}|%[sd]')
KU=re.compile('[\u0600-\u06ff]')
mask=lambda s:SL.sub('~S~',s).replace('\r\n','⏎').replace('\n','⏎')
def restore(en,ku):
    it=iter(SL.findall(en))
    ku=re.sub('~S~',lambda m:next(it),ku)
    return re.sub(' *⏎ *','\n',ku) if '\n' in en else ku
def check(en,ku):
    m=mask(en)
    if sorted(TAG.findall(m))!=sorted(TAG.findall(ku)) or ku.count('~')%2: return 'tags'
    if sorted(CODE.findall(m))!=sorted(CODE.findall(ku)): return 'codes'
    if not TAG.sub('',ku).strip(): return 'empty'
    return None
out=P(os.environ.get('OUTFILE','translated.jsonl'));badf=P('failed.jsonl');lock=threading.Lock();done=set()
if os.path.exists(out):
    for l in open(out,encoding='utf-8'):
        try: done.add(json.loads(l)[0])
        except Exception: pass
cf=P('cost.json');cost=json.load(open(cf)) if os.path.exists(cf) else {'in':0,'out':0,'usd':0,'req':0}
fo=open(out,'a',encoding='utf-8');fb=open(badf,'a',encoding='utf-8');stop=threading.Event();stat=collections.Counter();t0=time.time()
def api(text,tier='flex'):
    body={'systemInstruction':{'parts':[{'text':SYS}]},'contents':[{'role':'user','parts':[{'text':text}]}],
     'generationConfig':{'maxOutputTokens':32000,'thinkingConfig':{'thinkingLevel':'low'}},'serviceTier':tier,
     'safetySettings':[{'category':'HARM_CATEGORY_'+c,'threshold':'OFF'} for c in('HARASSMENT','HATE_SPEECH','SEXUALLY_EXPLICIT','DANGEROUS_CONTENT')]}
    for a in range(9):
        if stop.is_set(): return None,'stopped'
        r=urllib.request.Request(f'https://generativelanguage.googleapis.com/v1beta/models/{MODEL}:generateContent',json.dumps(body).encode(),{'Content-Type':'application/json','x-goog-api-key':KEY})
        try:
            d=json.load(urllib.request.urlopen(r,timeout=600));break
        except urllib.error.HTTPError as e:
            m=e.read().decode('utf8','replace')[:400];stat['http%d'%e.code]+=1
            if e.code in(400,401,403) or 'spend' in m.lower() or 'credits' in m.lower():
                with lock: print('FATAL',e.code,m,flush=True)
                stop.set();return None,'fatal'
            if a==0 and stat['http%d'%e.code]<3: print('retry',e.code,m[:300],flush=True)
        except Exception as e: stat[type(e).__name__]+=1
        time.sleep(min(90,4*2**a))
    else: return None,'retries'
    u=d.get('usageMetadata',{});i=u.get('promptTokenCount',0);o=u.get('candidatesTokenCount',0)+u.get('thoughtsTokenCount',0)
    with lock:
        cost['in']+=i;cost['out']+=o;cost['req']+=1;cost['usd']=(cost['in']*PIN+cost['out']*POUT)/1e6;stat['think']+=u.get('thoughtsTokenCount',0);stat['tier:'+str(u.get('serviceTier'))]+=1
        json.dump(cost,open(cf,'w'))
        if cost['usd']>BUDGET and not stop.is_set(): print('BUDGET reached',cost,flush=True);stop.set()
    c=(d.get('candidates') or [{}])[0]
    return ''.join(p.get('text','') for p in c.get('content',{}).get('parts',[]) if not p.get('thought')),c.get('finishReason') or str(d.get('promptFeedback'))
def run(table,ids,depth=0):
    ids=[i for i in ids if i not in done]
    if not ids or stop.is_set(): return
    txt,why=api(f'[table: {table}]\n'+'\n'.join(f'{n}|{mask(S[i])}' for n,i in enumerate(ids,1)))
    if txt is None: return
    got={}
    for l in txt.split('\n'):
        m=re.match(r'\s*(\d+)\s*\|(.*)',l)
        if m and 1<=int(m[1])<=len(ids): got[int(m[1])]=m[2].strip()
    miss=[]
    with lock:
        for n,i in enumerate(ids,1):
            k=got.get(n);p='missing' if not k else check(S[i],k)
            if p: miss.append(i);stat['bad:'+p]+=1
            else: fo.write(json.dumps([i,restore(S[i],k)],ensure_ascii=False)+'\n');done.add(i);stat['ok']+=1
        fo.flush()
        if why not in('STOP',): stat['finish:'+why[:40]]+=1
    if miss:
        if depth>=3 or (len(ids)==1 and depth>=2):
            with lock:
                for i in miss: fb.write(json.dumps([i,S[i],got.get(ids.index(i)+1),why],ensure_ascii=False)+'\n')
                fb.flush()
        elif len(miss)==len(ids) and len(ids)>1:
            h=len(miss)//2;run(table,miss[:h],depth+(len(ids)<6));run(table,miss[h:],depth+(len(ids)<6))
        else: run(table,miss,depth+1)
todo=[c for c in C if any(i not in done for i in c['ids'])]
if LIM: todo=todo[::max(1,len(todo)//LIM)][:LIM]
print('requests to do',len(todo),'already done lines',len(done),flush=True)
last=[0]
def job(c):
    try: run(c['table'],c['ids'])
    except Exception as e: stat['EXC '+repr(e)[:80]]+=1
    with lock:
        stat['jobs']+=1
        if time.time()-last[0]>60: last[0]=time.time();print(f"{time.strftime('%H:%M:%S')} {stat['jobs']}/{len(todo)} req, lines {len(done)}/{sum(len(c['ids']) for c in C)}, ${cost['usd']:.2f}, {dict(stat)}",flush=True)
with ThreadPoolExecutor(WORK) as ex: list(ex.map(job,todo))
print('END',round(time.time()-t0),'s lines',len(done),cost,dict(stat),flush=True)
