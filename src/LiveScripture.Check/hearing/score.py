import sys,re,os
h=os.path.dirname(os.path.abspath(__file__)); L=[l.strip() for l in open(h+'/lines.txt')]
N={'24':'twenty four','8':'eight','28':'twenty eight','91':'ninety one','1':'one','828':'eight twenty eight','8:28':'eight twenty eight'}
def W(s):
    s=s.lower().replace(':',' '); return ' '.join(N.get(w,w) for w in re.findall(r"[a-z0-9]+",s.replace("'",""))).split()
ref=[]
for l in L: ref+=W(l)*2 if False else W(l)+W(l)
def ed(a,b):
    p=list(range(len(b)+1))
    for i,x in enumerate(a,1):
        q=[i]
        for j,y in enumerate(b,1): q.append(min(p[j]+1,q[-1]+1,p[j-1]+(x!=y)))
        p=q
    return p[-1]
F=[{l.split('\t')[0]:l.rstrip('\n').split('\t') for l in open(f,encoding='utf-8') if '\t' in l} for f in sys.argv[1:]]
for k in F[0]:
    o=[]
    for f in F:
        if k not in f: o.append('-'); continue
        g=W(f[k][3]); o.append(f"{f[k][1]:>3} phrases, "+(f"{len(g)} invented words: {f[k][3][:70]}" if k[0]=='2' else f"{max(0,100-100*ed(ref,g)/len(ref)):.0f}% right"))
    print(f"{k:22}",'   ||   '.join(o))
