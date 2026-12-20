"""Turn redo_out.jsonl into ..\\fixes\\redo.tsv (English<TAB>Sorani) so build.py picks it up."""
import json, sys
sys.stdout.reconfigure(encoding='utf-8')
S = json.load(open('strings.json', encoding='utf-8')); R = {}
for l in open('redo_out.jsonl', encoding='utf-8'):
    try: i, k = json.loads(l); R[S[i]] = k.replace('\t', ' ').replace('\n', ' ').strip()
    except Exception: pass
with open('../fixes/redo.tsv', 'w', encoding='utf-8') as f:
    for e, k in R.items():
        if k: f.write(e.replace('\t', ' ').replace('\n', ' ') + '\t' + k + '\n')
print('redo lines written', len(R))
