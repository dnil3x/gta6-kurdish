"""Collect lines that still need work: English swear without Sorani swear, leftovers, glued/English text, missing."""
import sys, re, json, glob, os
sys.path.insert(0, '.'); sys.stdout.reconfigure(encoding='utf-8')
import scan
S = scan.S
M = {}  # merged English -> Sorani, same as build.py
for i, k in scan.T.items(): M[S[i]] = k
for f in sorted(glob.glob('../fixes/*.tsv'), key=os.path.getmtime):
    for l in open(f, encoding='utf-8-sig'):
        a = l.rstrip('\r\n').split('\t')
        if len(a) >= 2 and a[0] in M and a[-1].strip(): M[a[0]] = a[-1].strip()
EN = re.compile(r"\b(fuck\w*|motherfuck\w*|shit\w*|bitch\w*|asshole\w*|ass\b|dick\w*|pussy|bastard\w*|cunt\w*|cock\w*|goddamn\w*|damn\w*|whore\w*|slut\w*|twat\w*|prick\w*|bullshit|dumbass|jackass)", re.I)
KU = re.compile(r"گان|گێو|بتگێم|گوو|قەحبە|کونەگوو|کیر|کێر|قوز|زۆڵ|سەگباب|بێشەرەف|حیز|نەفرەت|قوڕ|دایکقەحبە|گووچوو|کەر|قن|بێناموس|تف|گوە|گۆ\b|گو\b|قون|گواو|گون|تەرەس|سەگ|بەبەرد|کوونی|قەواد|گەواد|حەرامزادە|بێ ?ناموس|کەڵەگا|گەمژە|ناپیاو|تیز|قوڕبەسەر|لەعنەت|دایکت|خوشکت|تۆڵە")
soft = [i for i in scan.need if EN.search(S[i]) and not KU.search(M.get(S[i], ''))]
other = [i for k, v in scan.bad.items() for i in v if i not in set(soft)]
miss = [i for i in scan.need if S[i] not in M and i not in set(soft) and i not in set(other)]
ids = sorted(set(soft) | set(other) | set(miss))
print('soft swear', len(soft), '| other bad', len(other), '| missing', len(miss), '| total', len(ids), '| chars', sum(len(S[i]) for i in ids))
chunks = [{'table': 'redo', 'ids': ids[n:n + 100]} for n in range(0, len(ids), 100)]
json.dump(chunks, open('chunks_redo.json', 'w')); json.dump(ids, open('redo_ids.json', 'w'))
