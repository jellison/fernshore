"""Synthesize the P0 field recordings. Run with Python, NumPy and SciPy.
All sounds come from seeded noise, damped resonators and harmonic oscillators.
"""
from pathlib import Path
import wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.interpolate import PchipInterpolator

OUT = Path(__file__).resolve().parents[1] / "Game" / "Audio"
RATE = 22050
rng = np.random.default_rng(181649)
u = rng.uniform
tau = 2 * np.pi


def timeline(seconds):
    return np.arange(round(seconds * RATE)) / RATE


def rms(y):
    return np.mean(y ** 2) ** .5


def band(t, low, high):
    """Noise in the given band. Warm the filter with a copy of the tail."""
    y = rng.standard_normal(len(t))
    sos = butter(2, [low, high], btype='bandpass', fs=RATE, output='sos')
    y = sosfilt(sos, np.concatenate((y[-RATE:], y)))[-len(t):]
    return y / rms(y)


def impulse(t, start, decay, rise=.001):
    x = np.maximum(0., t-start)
    return (1-np.exp(-x/rise)) * np.exp(-x/decay)


def contour(t, pairs):
    return PchipInterpolator(*zip(*pairs))(np.clip(t, pairs[0][0], pairs[-1][0]))


def write(name, y, loop=False):
    """Normalize assets to roughly -18 dB RMS at their loudest 100 ms."""
    y = y.copy()
    if not loop:
        n = int(.018*RATE)
        y[:24] *= np.linspace(0, 1, 24)[:,None] if y.ndim == 2 else np.linspace(0,1,24)
        y[-n:] *= np.linspace(1, 0, n)[:,None] if y.ndim == 2 else np.linspace(1,0,n)
    power = y**2 if y.ndim == 1 else np.mean(y**2, axis=1)
    prefix = np.cumsum(power)
    window = RATE//10
    peak = np.sqrt((prefix[window:] - prefix[:-window]).max()/window)
    y *= .126/peak
    y = .90*np.tanh(y/.90)
    pcm = np.round(32767*y).astype('<i2')
    with wave.open(str(OUT / (name+'.wav')),'wb') as out:
        out.setnchannels(y.ndim)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(pcm.tobytes())
    print(f'{name:<15s} {len(y)/RATE:6.2f}s   {20*np.log10(rms(y)):5.1f} dB RMS   {20*np.log10(abs(y).max()):5.1f} dB peak')


def coast():
    """Overlapping breakers and shore wash with continuously wrapped envelopes."""
    t = timeline(23.5)
    period = len(t)/RATE
    def swell(delay):
        x = (t-delay+1.3)%period-1.3
        return np.exp(-.5*(x/np.where(x<0,.48,1.55))**2)
    breakers = [(0.,.85),(3.5,1.11),(9.,.56),(12.4,.95),(17.,1.23),(20.9,.58)]
    def surf(phase):
        return sum(amp*swell(start+phase) for start,amp in breakers)
    # Long wash rolls in left to right. The common low end keeps the shore centered.
    base = (.33+.67*surf(-.36))*band(t,44,174)
    gust = .58+.19*np.cos(tau*t*2/period)+.09*np.sin(tau*t*7/period)
    breeze = gust*band(t,78,330)
    grit = band(t,220,880)
    channels = []
    for shift in [-.21,.21]:
        wash = surf(shift)
        foam = surf(shift+.45)
        flutter = 1+.13*band(t,5,15)
        side = (.41*base+.39*breeze+
                (.25+.54*wash)*(.42*grit+.66*band(t,170,1070))+
                (.07+.35*foam**1.25)*band(t,680,2350)*flutter+
                (.022+.115*foam)*band(t,2450,6700)*flutter+
                .15*gust*band(t,330,770))
        channels.append(side)
    write('shore',np.column_stack(channels),loop=True)


def bird(n):
    # Pitched, breathy whistles with occasional harmonics and soft trail echoes.
    t = timeline(1.58)
    patterns = [[(0,.155,1780,2650,1490),(.207,.27,2140,2650,1290),(.69,.145,1750,1980,1050)],
                [(0,.33,1230,1740,980),(.43,.245,1310,1550,920)],
                [(0,.074,1730,2160,1920),(.14,.105,1900,2400,1880),(.54,.19,1620,2320,1350),(.8,.20,1360,2410,1350)]]
    y = t*0
    for onset,dur,lo,mid,end in patterns[n]:
        p = np.clip((t-onset)/dur,0,1)
        freq = contour(p,[(0,lo),(.22,mid),(.73,mid*.84),(1,end)])
        freq *= 1+.013*np.sin(121*t)+.004*band(t,33,87)
        phi = tau*np.cumsum(freq)/RATE
        y += (.74+u(0,.26))*np.sin(np.pi*p)**1.3*(np.sin(phi)+.11*np.sin(2*phi)+.067*band(t,980,2600))
    y += np.roll(y,int(.14*RATE))*.14+np.roll(y,int(.235*RATE))*.093
    write('bird'+str(n),np.column_stack((y*(.7 if n==1 else 1.),np.roll(y,8 if n!=1 else -8)*(.68 if n!=1 else 1.))))


def grain(t, count, left, right, decay, low, high):
    y = t*0
    for _ in range(count):
        # Small hard particles settling at the end of an impact.
        start = u(left,right)
        q = int(start*RATE)
        dz = u(.48,1.5)*decay
        sl = slice(q, q+int(6*dz*RATE))
        x = t[sl]-start
        tone = np.sin(tau*u(low,high)*x)+.6*rng.standard_normal(len(x))
        y[sl] += u(.3,1.)*impulse(t[sl],start,dz,.00026)*tone
    return y


def step(n,heavy):
    t = timeline(.57 if heavy else .34)
    base = u(51,71) if heavy else u(92,128)
    dur = u(.103,.141) if heavy else u(.047,.075)
    y = impulse(t,.023,dur,.005)*(band(t,base*.65,base*1.7)+.43*band(t,base*1.6,base*4))
    y += impulse(t,.019,dur*.39,.005)*.55*band(t,230,770)
    y += impulse(t,.004,dur*.70,.014)*(.23 if heavy else .42)*band(t,1050,5650)
    toe = u(.06,.105)
    y += impulse(t,toe,.06,.009)*(.23*band(t,1500,3500)+.48*band(t,110,410))
    y += .7*grain(t,50,.026,.15,.0027,1450,4630)
    if heavy:
        x = np.maximum(0,t-.025)
        y += .81*impulse(t,.025,.099,.006)*np.sin(tau*(base*x+2.*(1-np.exp(-22*x))))
        y += impulse(t,.167,.074,.025)*.25*band(t,45,210)
    write(('stomp' if heavy else 'step')+str(n),y)


def knock(t,start,pitch=1.):
    # A beam has uneven partials and a short noisy contact transient.
    y = impulse(t,start,.017)*band(t,310,2650)*.51
    y += impulse(t,start,.063)*band(t,76,176)*.43
    for f,v,d in [(117,1.01,.057),(216,.87,.066),(501,.33,.045),(802,.16,.028),(1360,.22,.017)]:
        y += v*impulse(t,start,d)*np.sin(tau*f*pitch*(t-start))
    return y


def building():
    t = timeline(.60)
    y = knock(t,.017,.97)+.49*knock(t,.125,1.22)
    write('place', y+.6*grain(t,34,.011,.225,.004,840,3300))
    y = .47*band(t,290,1220)*impulse(t,0,.104,.022)
    y += grain(t,67,.033,.267,.004,260,3120)
    write('remove',y+.51*knock(t,.12,1.21)+.77*knock(t,.204,.8))
    t = timeline(.68)
    env = contour(t,[(0,0),(.042,.91),(.171,.87),(.48,.13),(.63,0)])
    y = env*(.43*band(t,154,523)+.36*band(t,420,1240)+.19*band(t,910,4600))
    write('level', y+.87*grain(t,113,.035,.477,.004,508,2510)+.35*knock(t,.023,.64))
    t = timeline(1.08)
    y = .6*knock(t,.018,1.3)+knock(t,.691,.71)+.23*knock(t,.762,.81)
    y += .29*grain(t,20,.049,.15,.006,930,3180)
    for x in np.arange(.115,.69,.014):
        a = x+u(-.006,.006)
        segment = slice(int(a*RATE),int((a+.06)*RATE))
        p = 1.1+.5*np.sin(7.1*x)
        y[segment] += knock(t[segment],a,p)*u(.065,.18)
    write('gate', y)


def call():
    t = timeline(2.32)
    # An airy, pitched exhalation through a long resonant crest.
    f0 = contour(t,[(0,57),(.12,72),(.30,92),(.51,111),(.76,107),(.97,95),(1.26,83),(1.48,73),(1.78,52)])
    f0 *= 1+.014*np.sin(tau*(4.15*t+.51*t*t))+.006*band(t,1,47)
    a = contour(t,[(0,0),(.066,.032),(.29,.48),(.55,.93),(.91,.76),(1.24,.53),(1.59,.23),(1.94,0)])
    a *= 1+.063*band(t,4,12)
    phi = tau*np.cumsum(f0)/RATE+.048*band(t,20,260)
    y = t*0
    for h in range(1,17):
        freq = h*f0
        resonance = (
            .35*np.exp(-.5*((freq-98)/65.)**2)+
            .92*np.exp(-.5*((freq-244)/73.)**2)+
            .43*np.exp(-.5*((freq-485)/93.)**2)+
            .13*np.exp(-.5*((freq-871)/150.)**2))
        y += resonance*(1+.073*band(t,2,16))*np.sin(h*phi+u(-.43,.43))
    flutter = np.sin(.502*phi+.2*band(t,5,13))
    y = a*np.tanh(.94*y+.18*flutter)*(1+.075*flutter)
    y += a*(.084*band(t,128,480)+.027*band(t,700,1300))
    y += (.087*impulse(t,.024,.234,.051)+.06*impulse(t,1.49,.18,.067))*band(t,315,1370)
    ir_t = timeline(.55)
    ir = impulse(ir_t,.02,.137,.018)*band(ir_t,91,1740)
    ir /= np.linalg.norm(ir)
    y += .055*fftconvolve(y,ir)[:len(y)]
    write('call',y)


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    coast()
    for i in range(3):
        bird(i)
        step(i,True)
    for i in range(4):
        step(i,False)
    building()
    call()
    total = sum(f.stat().st_size for f in OUT.glob('*.wav'))
    assert total < 3_000_000, total
    print(f'{total:,} bytes')
