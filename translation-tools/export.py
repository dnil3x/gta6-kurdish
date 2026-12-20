import json,os,re,sys
H=os.path.dirname(os.path.abspath(__file__));sys.path.insert(0,H)
from shape_ku import normalize
from openpyxl import Workbook
from openpyxl.cell import WriteOnlyCell
from openpyxl.styles import Font,Alignment
S=json.load(open(os.path.join(H,'strings.json'),encoding='utf-8'));T={}
for f in('translated.jsonl','fixed.jsonl'):
    p=os.path.join(H,f)
    if os.path.exists(p):
        for l in open(p,encoding='utf-8'):
            try: i,k=json.loads(l);T[i]=normalize(k)
            except Exception: pass
need=[i for c in json.load(open(os.path.join(H,'chunks.json'))) for i in c['ids']]
D=os.path.join(H,'..','Kurdish-Translation');os.makedirs(D,exist_ok=True)
bad=re.compile('[\x00-\x08\x0b\x0c\x0e-\x1f]')
wb=Workbook(write_only=True);ws=wb.create_sheet('GTA VI');ws.freeze_panes='A2'
ws.column_dimensions['A'].width=9;ws.column_dimensions['B'].width=75;ws.column_dimensions['C'].width=75
def cell(v,**k):
    c=WriteOnlyCell(ws,value=v);c.data_type='s'
    for a,b in k.items(): setattr(c,a,b)
    return c
R=Alignment(horizontal='right',readingOrder=2);B=Font(bold=True)
ws.append([cell('#',font=B),cell('English',font=B),cell('کوردی',font=B,alignment=R)])
n=0
with open(os.path.join(D,'GTA6-Kurdish.tsv'),'w',encoding='utf-8-sig',newline='\n') as f:
    f.write('#\tEnglish\tKurdish\n')
    for i in need:
        if i not in T: continue
        n+=1;e,k=bad.sub('',S[i]),bad.sub('',T[i]);ws.append([n,cell(e),cell(k,alignment=R)])
        e,k=e.replace('\t',' '),k.replace('\t',' ');f.write(f"{n}\t{e}\t{k}\n".replace('\r','').replace('\n','\\n')[:-2]+'\n')
wb.save(os.path.join(D,'GTA6-Kurdish.xlsx'))
print('exported',n,'of',len(need))
