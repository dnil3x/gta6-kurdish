import re,json,sys;sys.path.insert(0,'.')
import scan
def glitch(e,k):
    b=scan.tag(k);src=e.lower()
    if re.search('[Ѐ-ӿ぀-鿿가-힯ऀ-෿]',b): return True
    return any(w.lower() not in src for w in re.findall(r"[A-Za-z]{2,}",b))
ids=[i for i in scan.need if glitch(scan.S[i],scan.T[i])]
