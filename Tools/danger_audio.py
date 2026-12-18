"""Synthesize P4's positional one-shots. Run python3 Tools/danger_audio.py.

The mono source clips share the shoreline generator's seeded noise,
22.05 kHz timeline and 100 ms loudness reference. No recordings needed.
"""
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
import audio
from audio import RATE, timeline, band, impulse, grain, contour, tau, u


def gliss(t, knots, jitter=.017):
    freq = contour(t, knots)*(1 + jitter*band(t, 8, 67))
    return tau*np.cumsum(freq)/RATE


def voice(t, pitches, levels, formants, rough=.05):
    """Air over vibrating folds, with resonances from the animal's airway."""
    env = contour(t, levels)
    base = gliss(t, pitches, rough*.4)
    shake = band(t, 3, 37)
    # A second, irregular vibration just below half the source frequency.
    uvula = np.sin(.49*base + .35*shake)
    breath = band(t, 160, 5300)
    phase = base + rough*(.7*shake + .14*breath + 1.35*uvula)
    open_fold = np.maximum(0, np.sin(phase))
    source = open_fold**6 * (1 + rough*2*uvula) - .15
    source += rough*.73 * (.17 + open_fold)*breath + .045*uvula
    y = 0
    for center, width, gain in formants:
        filt = butter(2, [center-width, center+width], btype="band", fs=RATE, output="sos")
        y += gain*sosfilt(filt, source)
    return env*(1 + .09*shake)*np.tanh(3*y)


def raptor(t, pitches, levels):
    bark = voice(t, pitches, levels, [(210, 97, .71), (546, 165, 1.13),
                                      (1070, 290, .83), (2320, 641, .43)], .27)
    grit = band(t, 1350, 4660)
    return bark + contour(t, levels)*(.13*grit + .11*band(t, 200, 740))


def parasaur(t, pitches, levels):
    # Same low crest and nasal resonances as the familiar follow call.
    breath = band(t, 155, 675)
    return (voice(t, pitches, levels, [(99, 58, 1.1), (243, 80, 1.9),
                                       (479, 82, 1.04), (871, 122, .42)], .086)
            + contour(t, levels)*(.08*breath + .034*band(t, 820, 1620)))


def impact(t, x, f, decay):
    p = np.maximum(0, t-x)
    tone = np.sin(tau*(f*p + 1.2*(1-np.exp(-p*63))))
    y = impulse(t, x, decay, .003) * (.78*tone + .63*band(t, .81*f, 2.7*f))
    return y + impulse(t, x, decay*.36)*(.44*band(t, 210, 880) + .21*band(t, 900, 4110))


def rustle(t, start, length):
    p = (t-start)/length
    env = contour(p, [(0, 0), (.19, .48), (.47, 1), (.8, .21), (1, 0)])
    fibers = (.29*band(t, 130, 870) + .53*band(t, 480, 2100) + .26*band(t, 1880, 6500))
    return env*fibers*(.86 + .27*band(t, 22, 109))


def render(name, y, echo=.066):
    # A sparse, short tail. Godot handles listener-relative spatialization.
    t = timeline(.4)
    ir = band(t, 140, 2740)*impulse(t, .047, .077, .013)
    ir /= np.linalg.norm(ir)
    y += echo*fftconvolve(y, ir)[:len(y)]
    y = sosfilt(butter(2, 44, btype='high', fs=RATE, output='sos'), y)
    assert np.isfinite(y).all() and np.max(np.abs(y)) > 0
    audio.write(name, y)


def threat():
    t = timeline(1.69)
    y = raptor(t, [(0, 93), (.065, 197), (.144, 308), (.28, 145), (.41, 108),
                   (.53, 189), (.61, 277), (.76, 241), (1, 166), (1.37, 78)],
               [(0, 0), (.03, .16), (.08, .87), (.197, .58), (.39, .01),
                (.49, .14), (.55, 1), (.76, .76), (1, .55), (1.36, 0)])
    # A ragged, decelerating trill on the end of the warning.
    y *= 1 + .27*np.sin(tau*(29*t - 7*t*t))*np.clip(t-.35, 0, .6)*1.6
    y += .23*impulse(t, 1.04, .164, .05)*band(t, 515, 1740)
    render("warning", y, .15)

    t = timeline(.49)
    y = raptor(t, [(0, 81), (.053, 122), (.22, 166), (.306, 255), (.4, 98)],
               [(0, 0), (.02, .69), (.084, .34), (.28, .92), (.43, 0)])
    y += .61*rustle(t, 0, .365) + .39*impact(t, .032, 126, .035)
    render("windup", y)

    t = timeline(.42)
    y = impact(t, .021, 142, .038) + .55*impact(t, .042, 312, .024)
    y += .9*grain(t, 27, .018, .055, .004, 1130, 5200)
    y += .6*rustle(t, 0, .142) + .3*impulse(t, .074, .061)*band(t, 530, 2920)
    render("snap", y)


def casualty():
    t = timeline(1.67)
    y = parasaur(t, [(0, 126), (.11, 169), (.22, 140), (.65, 88), (.96, 68)],
                 [(0, 0), (.057, .92), (.2, 1), (.45, .62), (.9, .22), (1.3, 0)])
    y += .66*impact(t, .27, 79, .086) + 1.5*impact(t, .486, 55, .15)
    y += .68*grain(t, 160, .48, .92, .006, 430, 2780) + .61*rustle(t, .35, .73)
    render("collapse", y, .11)

    t = timeline(1.64)
    y = parasaur(t, [(0, 67), (.23, 129), (.33, 116), (.46, 127), (.78, 87),
                     (.92, 68), (1.07, 85), (1.31, 57)],
                 [(0, 0), (.08, .34), (.25, 1), (.36, .62), (.46, .88),
                  (.79, .34), (.93, .065), (1.09, .41), (1.42, 0)])
    render("cry", y, .134)

    t = timeline(1.28)
    # Tightening a cloth wrap followed by a relieved, low nasal sigh.
    y = .59*rustle(t, .002, .175) + .41*rustle(t, .142, .21)
    y += .44*impact(t, .245, 157, .038)
    y += parasaur(t, [(0, 64), (.41, 88), (.58, 79), (.88, 62), (1.05, 54)],
                  [(0, 0), (.255, 0), (.45, .94), (.6, .7), (.9, .28), (1.12, 0)])
    y += .24*impulse(t, .53, .2, .09)*band(t, 230, 740)
    render("rescue", y)


def person():
    t = timeline(.52)
    y = rustle(t, .002, .305) + .54*impact(t, .019, 111, .045)
    y += .38*grain(t, 28, .005, .126, .005, 840, 3170)
    y += .72*impact(t, .207, 98, .063)
    render("dodge", y, .018)

    t = timeline(.49)
    y = .86*impact(t, .009, 88, .087) + .59*rustle(t, 0, .18)
    y += voice(t, [(0, 129), (.062, 163), (.117, 137), (.28, 87)],
               [(0, 0), (.043, .83), (.094, 1), (.18, .51), (.317, 0)],
               [(420, 145, 1.6), (1060, 209, .84), (2350, 330, .4)], .182)
    render("hurt", y, .025)

    t = timeline(.92)
    phase = gliss(t, [(0, 740), (.061, 1210), (.126, 1160), (.18, 953), (.228, 929),
                      (.306, 1442), (.41, 1510), (.58, 1100), (.64, 869)], .009)
    amp = contour(t, [(0, 0), (.042, .81), (.115, .78), (.182, 0),
                      (.219, 0), (.27, 1), (.47, .92), (.635, 0)])
    y = amp*(np.sin(phase) + .115*np.sin(2*phase) + .071*band(t, 810, 3060))
    y += .057*impulse(t, 0, .21, .054)*band(t, 1820, 5300)
    render("lure", y, .15)


if __name__ == "__main__":
    audio.OUT = audio.OUT / 'Danger'
    audio.OUT.mkdir(parents=True, exist_ok=True)
    threat()
    casualty()
    person()
