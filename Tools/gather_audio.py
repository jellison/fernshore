"""Original short mono impacts and rustles for nearby harvesting. Python 3."""
from math import exp, sin, tau
from pathlib import Path
from random import Random
import struct
import wave

folder=Path(__file__).resolve().parents[1]/'Game/Audio/Gather'
folder.mkdir(exist_ok=True)
rate=44100
rng=Random(11209)

def transient(start,strength,duration,bands,noise=.4,tone=.32):
    low=high=0
    voices=[(hz*tau,amp,rng.uniform(0,tau)) for hz,amp in bands]
    for i in range(int(duration*rate)):
        t=i/rate
        j=i+int(start*rate)
        sample=rng.uniform(-1,1)
        low+=.053*(sample-low)
        high+=tone*(sample-high)
        body=sum(a*sin(f*t+phase) for f,a,phase in voices)
        out[j]+=strength*min(1,t/.0013)*exp(-7*t/duration)*(body+(high-low)*noise)

def brush(start,span,count,volume):
    for i in range(count):
        transient(start+rng.random()*span,rng.uniform(.25,1)*volume,
                  rng.uniform(.034,.153),[],1,rng.uniform(.17,.68))

for item in ['wood','stone','reed','bloom','poppy','timber']:
    out=[0.]*rate
    if item in ('wood','timber'):
        if item=='timber':
            transient(0,1,.53,[(105,.49),(233,.41),(425,.16),(840,.08)],.81,.57)
            transient(.018,.82,.64,[(73,.31),(141,.18),(359,.12)],.38,.15)
            brush(.06,.24,21,.13)
        for i in range(6):
            f=rng.uniform(320,730)
            transient(.044*i+rng.random()*.021,.44/(1+.61*i),.18,
                      [(f,.49),(f*2.38,.2),(f*3.82,.1)],.75,.68)
    elif item=='stone':
        for i,t in enumerate([0,.037,.07,.142,.232,.265]):
            f=rng.uniform(1180,1820)
            transient(t,.77/(1+.43*i),.21,[(f,.31),(f*1.78,.12),(f*3.25,.08),(f*.44,.22)],.96,.86)
        brush(.01,.118,14,.11)
    else:
        reeds=item=='reed'
        brush(0,.18 if reeds else .124,34 if reeds else 19,.21)
        brush(.089,.24,18,.092)
        f={'poppy':1030,'bloom':552,'reed':418}[item]
        transient(.043,.42,.12,[(f,.49),(1.67*f,.28)],.82,.68)
        if item=='poppy':
            transient(.056,.27,.42,[(2020,.46),(3205,.19)],.32,.62)
    n=max(i for i,x in enumerate(out) if abs(x)>.0001)+1
    peak=max(map(abs,out))
    gain=(.6 if item in ('bloom','reed','poppy') else .86)*32767/peak
    with wave.open(str(folder/(item+'.wav')),'wb') as f:
        f.setparams((1,2,rate,0,'NONE','not compressed'))
        f.writeframes(b''.join(struct.pack('<h',int(x*gain)) for x in out[:n]))
