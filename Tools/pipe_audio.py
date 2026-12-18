"""Short reed breath, air pop and a fading rush. Original mono game sound."""
import math, random, wave, struct
from pathlib import Path
rand=random.Random(417)
rate=44100
def signal():
    low=fast=phase=0
    for i in range(int(.39*rate)):
        t=i/rate
        air=rand.uniform(-1,1)
        low+=.065*(air-low)
        fast+=.41*(air-fast)
        phase+=math.tau*(270+700*math.exp(-t*33))/rate
        sample=(fast-low)*.74*math.exp(-t*14)+.27*math.sin(phase)*math.exp(-t*44)
        sample+=.1*math.sin(phase*.5)*math.exp(-t*16)
        yield int(max(-1,min(1,sample*min(1,t/.002)))*32767)
with wave.open(str(Path(__file__).resolve().parents[1]/'Game/Audio/Danger/pipe.wav'),'wb') as f:
    f.setparams((1,2,rate,0,'NONE','not compressed'))
    f.writeframes(b''.join(struct.pack('<h',n) for n in signal()))
