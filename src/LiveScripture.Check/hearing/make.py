# Makes the recordings for the hearing test: quiet speech, whispers and noisy rooms, from Windows' own voices.
# 1. say.ps1 speaks lines.txt into src\  2. python make.py fills clips\
# 3. LiveScripture.exe --snapshot OUT --hear clips   4. python score.py OUT\hear.txt
import numpy as np, glob, os
from scipy.io import wavfile
from scipy.signal import lfilter, butter
rng=np.random.default_rng(7); SR=16000; here=os.path.dirname(os.path.abspath(__file__)); out=os.path.join(here,'clips'); os.makedirs(out,exist_ok=True)
L=[wavfile.read(f)[1]/32768. for f in sorted(glob.glob(here+'/src/*.wav'))]
def trim(x):
    e=np.where(np.abs(x)>.01)[0]; return x[max(0,e[0]-800):e[-1]+1600]
L=[trim(x) for x in L]
def rms(x): a=x[np.abs(x)>.01*np.abs(x).max()]; return np.sqrt((a**2).mean())
def whisper(x,o=18,n=480,h=240):   # keep the mouth shape (LPC), swap the voice for breath
    x=lfilter([1,-.95],1,x); y=np.zeros(len(x)+n); w=np.hanning(n)
    for i in range(0,len(x)-n,h):
        s=x[i:i+n]*w; r=np.correlate(s,s,'full')[n-1:n+o]
        if r[0]<1e-7: continue
        r=r.copy(); r[0]*=1.001
        A=np.array([[r[abs(a-b)] for b in range(o)] for a in range(o)]); a=np.linalg.solve(A,r[1:])
        g=np.sqrt(max(1e-12,r[0]-a@r[1:])/n)
        y[i:i+n]+=lfilter([1],np.r_[1,-a],rng.standard_normal(n)*g)*w
    b,c=butter(2,300/(SR/2),'high'); return lfilter(b,c,lfilter([1],[1,-.6],y))
def seq(ls,level,gap=1.3):
    p=[np.zeros(SR*2)]
    for x in ls: p+=[x/rms(x)*level,np.zeros(int(SR*gap))]
    return np.concatenate(p)
db=lambda d:10**(d/20)
hiss=lambda n,l:rng.standard_normal(n)*l
def fan(n):
    x=lfilter([1],[1,-.97],rng.standard_normal(n)); t=np.arange(n)/SR; x=x/x.std()+.7*np.sin(2*np.pi*50*t)+.5*np.sin(2*np.pi*100*t); return x/x.std()
def crowd(n):
    y=np.zeros(n)
    for k in range(14):
        c=np.concatenate([L[j][::-1]/rms(L[j]) for j in rng.permutation(len(L))]); y+=np.roll(np.resize(c,n),rng.integers(n))
    return y/y.std()
def save(n,x): wavfile.write(f'{out}/{n}.wav',SR,(np.clip(x,-.99,.99)*32767).astype(np.int16)); print(n,round(len(x)/SR),'s')
base=db(-22); H=db(-66)
W=[whisper(x) for x in L]
def add(n,ls,lv,noise=None,nl=0):
    x=seq(ls,lv); x=x+hiss(len(x),H)
    if noise is not None: x=x+noise(len(x))*nl
    save(n,x)
add('01-normal',L,base); add('02-quiet',L,db(-42)); add('03-very-quiet',L,db(-50))
add('04-whisper',W,db(-36)); add('05-whisper-far',W,db(-46)); add('06-whisper-fan',W,db(-36),fan,db(-40))
add('07-fan',L,base,fan,db(-28)); add('08-crowd-10',L,base,crowd,db(-32)); add('09-crowd-5',L,base,crowd,db(-27)); add('10-quiet-fan',L,db(-42),fan,db(-46))
x=seq(L,base); n=np.concatenate([np.zeros(SR*20),fan(len(x)-SR*20)*db(-30)]); save('11-fan-switches-on',x+n+hiss(len(x),H))
n=SR*60; save('20-silence',hiss(n,H)); save('21-only-fan',fan(n)*db(-30)); save('22-only-crowd',crowd(n)*db(-34)); 
t=hiss(n,H)
for k in range(12):
    i=SR*(3+k*4); t[i:i+400]+=rng.standard_normal(400)*np.exp(-np.arange(400)/80)*.3; t[i+SR:i+SR+3000]+=lfilter(*butter(2,.3),rng.standard_normal(3000))*np.hanning(3000)*.05
save('23-only-bumps',t)
from scipy.signal import fftconvolve
def hall(x,rt=1.4):
    n=int(SR*rt); h=rng.standard_normal(n)*np.exp(-6.9*np.arange(n)/n); h*=.045; h[0]=1; return fftconvolve(x,h)
def go(n,ls,lv,gap=1.3,noise=None,nl=0,echo=False):
    x=seq(ls,lv,gap)
    if echo: x=hall(x)
    x=x+hiss(len(x),H)
    if noise is not None: x=x+noise(len(x))*nl
    save(n,x)
go('30-hall',L,base,echo=True); go('31-whisper-hall',W,db(-40),echo=True)
go('32-whisper-crowd',W,db(-36),noise=crowd,nl=db(-44)); go('33-no-pauses',L,base,gap=.12); go('34-no-pauses-quiet-fan',L,db(-44),gap=.12,noise=fan,nl=db(-48))
go('35-very-far',L,db(-56)); go('36-whisper-very-far',W,db(-54)); go('37-crowd-0',L,base,noise=crowd,nl=db(-22)); go('38-loud-hall-crowd',L,base,echo=True,noise=crowd,nl=db(-30))
p=[np.zeros(SR*2)]
for k,(a,b) in enumerate(zip(L,W)): p+=[(a/rms(a)*base) if k%2==0 else (b/rms(b)*db(-42)),np.zeros(int(SR*.9))]
x=np.concatenate(p); save('39-loud-then-whisper',x+hiss(len(x),H))
def organ(n):
    t=np.arange(n)/SR; y=np.zeros(n)
    ch=[(196,247,294),(262,330,392),(220,262,330),(147,185,220)]
    for k,c in enumerate(np.resize(np.arange(4),n//(4*SR)+1)):
        a=slice(k*4*SR,min(n,(k+1)*4*SR)); tt=t[a]
        if len(tt)==0: break
        e=np.minimum(1,np.minimum((tt-tt[0])/.15,(tt[-1]-tt)/.15+.05))
        for f in ch[c]:
            for h,g in ((1,1),(2,.6),(3,.35),(4,.2)): y[a]+=g*np.sin(2*np.pi*f*h*tt*(1+.0005*np.sin(6*tt)))*e
    return y/y.std()
go('40-organ-under',L,base,noise=organ,nl=db(-32)); go('41-organ-loud',L,base,noise=organ,nl=db(-26)); go('42-whisper-organ',W,db(-36),noise=organ,nl=db(-46))
n=SR*60; save('24-only-loud-crowd',crowd(n)*db(-22)); save('25-only-organ',organ(n)*db(-26))
