"""Deterministic, nonverbal sound design for abyss encounters. Python + NumPy."""
from pathlib import Path
import wave
import numpy as np

root = Path(__file__).resolve().parents[2]/"Assets/BelowTheSurface/Resources/DiveSounds"
rate = 32000
rng = np.random.default_rng(9151)


def seconds(n):
    return np.arange(int(rate*n))/rate


def export(name, x):
    edge = np.minimum(np.arange(x.size), np.arange(x.size)[::-1])
    x *= np.minimum(1, edge/(rate*.012))
    x /= max(.01, np.max(np.abs(x)))
    with wave.open(str(root/(name+".wav")), "wb") as f:
        f.setparams((1, 2, rate, 0, 'NONE', 'NONE'))
        f.writeframes(np.rint(23500*x).astype('<i2').tobytes())


def band(t, center, width):
    freq = np.fft.rfftfreq(t.size, 1/rate)
    spectrum = np.fft.rfft(rng.normal(size=t.size))
    x = np.fft.irfft(spectrum*np.exp(-.5*((freq-center)/width)**2), n=t.size)
    return x/np.std(x)


def tone(t, hz):
    return np.sin(np.cumsum(np.broadcast_to(hz,t.shape))*(2*np.pi/rate))


def echo(x, delay, damping):
    y = x.copy()
    for i in range(1, 5):
        n = int(i*delay*rate)
        y[n:] += damping**i*x[:-n]
    return y


for name, fundamental, tail in [('KeelKnock', 83, .31), ('VisorKnock', 234, .17)]:
    x = np.zeros_like(seconds(3.1))
    for start, gain in [(.07, .81), (.52, .68), (1.29, 1)]:
        t = seconds(1.56)
        ring = sum(a*tone(t, fundamental*f*(1+.06*np.exp(-50*t)))*np.exp(-t*d/tail)
                   for f, a, d in [(1,1,1),(1.67,.47,1.42),(2.81,.23,.9),(6.4,.21,3)])
        hit = ring + .82*band(t, 690, 410)*np.exp(-79*t)
        k = int(start*rate)
        x[k:k+len(t)] += hit*gain
    export(name, echo(x,.074,.21))

t = seconds(4.8)
lung = .63*np.exp(-((t-.94)/.54)**2)+np.exp(-((t-2.94)/.89)**2)
x = lung*(.35*band(t,330,140)+.14*band(t,1070,230)+.09*band(t,2100,680))
export('OtherBreath', echo(x+.17*lung*tone(t,84+12*lung), .086, .39))
t = seconds(4.1)
gate = np.clip(1.3*np.sin(7*t)+.52*np.sin(19*t)+.22*band(t,12,5),0,1)
x = gate*(tone(t,461+46*np.sin(8*t)+19*np.sin(31*t))+.42*tone(t,696+8*np.sin(17*t)))
export('DeadChannel', (.17*band(t,1820,540)+.18*band(t,700,150)*gate+.37*x)*np.sin(t*np.pi/4.1)**.56)
t = seconds(1.16)
export('Undertone', (tone(t,61+45*np.exp(-11*t))+.48*tone(t,129-26*t)+.16*band(t,204,52))
       *(1-np.exp(-26*t))*np.exp(-3*t))
t = seconds(7)
wail = 79+13*np.cos(.77*t)+1.24*np.sin(5.2*t)
x = tone(t,wail)+.34*tone(t,wail*1.52)+.29*tone(t,2*wail+1.5)+.13*band(t,117,68)
export('ShelfSong',echo(x*np.sin(np.pi*t/7)**2,.28,.53))

# Blood Moon. Three small irregular taps, a reversed regulator draw, a
# detuned rush and a much shorter, distinct contact sound for school fish.
rng = np.random.default_rng(21970)
x = np.zeros_like(seconds(1.36))
for start, gain, key in [(.02,.85,1), (.18,.45,1.16), (.71,1,.91)]:
    t = seconds(.61)
    f = key*(1+.17*np.exp(-t*85))
    click = sum(a*tone(t, hz*f)*np.exp(-t*d)
                for hz, a, d in [(123,1,34), (405,.32,27), (927,.16,18), (1740,.11,41)])
    k = int(start*rate)
    drag = band(t, 960,320)*np.exp(-8*t)*(1-np.exp(-t*34))
    grain = np.maximum(0,band(t,38,17))**1.7
    x[k:k+t.size] += gain*(click+band(t, 720,390)*np.exp(-56*t)*.8 + .22*drag*grain)
export("LunarTaps",echo(x,.049,.25))

t = seconds(2.24)
draw = np.clip(t/1.54,0,1)**1.65 * np.exp(-np.maximum(t-1.54,0)*26)
air = band(t,410,172)*.32 + band(t,1190,318)*.12 + band(t,2240,140)*.037
throat = tone(t,81+15*t+3*np.sin(t*21)) + .46*tone(t,161+32*t)
export("LunarInhale",echo(draw*(air*(1+.2*np.sin(t*34))+.29*throat),.084,.34))

t = seconds(1.94)
hit = (1-np.exp(-t*200))*np.exp(-t*4.95)
pitch = 51+202*np.exp(-t*11)+7*np.sin(46*t)
jaw = (tone(t,pitch)+.4*tone(t,pitch*1.53)+.32*band(t,485,290))*hit
roar = (.41*band(t,187,55)+.22*band(t,332,81)+.11*band(t,1500,660))
roar *= (.7+.21*np.sin(183*t)+.16*np.sin(110*t))*(1-np.exp(-32*t))*np.exp(-2.9*t)
fall = tone(t,352+520*np.exp(-6*t)+31*np.sin(71*t))*.16*np.exp(-4*t)
export("LunarRush",echo(np.tanh(1.56*(jaw+roar+fall)),.112,.36))

t = seconds(.68)
snap = 1.3*band(t,1370,730)*np.exp(-64*t)+tone(t,88+121*np.exp(-43*t))*np.exp(-29*t)
for k in (.025, .043, .072):
    snap += band(t,2410,1090)*np.exp(-((t-k)/.004)**2)*.41
snap += .31*band(t,410,180)*np.exp(-((t-.134)/.079)**2)
export("LunarNip",echo(snap,.041,.31))

# Deep soundings. Independent seed so additions never change legacy cues.
rng = np.random.default_rng(892101)

def envelope(t, pos, attack, decay):
    d = np.maximum(0, t-pos)
    return (1-np.exp(-d/attack))*np.exp(-d/decay)


# The joint gives way first. A brittle front branches out at irregular intervals,
# followed by thinner resonances and the low flex of the whole pane.
for level, name in enumerate(("GlassCraze", "GlassSplit", "GlassFail")):
    t = seconds(1.24+level*.27)
    crack = band(t, 2750, 1310)
    body = band(t, 470, 186)
    chink = band(t, 5890, 1650)
    x = np.zeros_like(t)
    for cluster, at in enumerate(((.024,.136),(.026,.098,.463),(.026,.087,.223,.58))[level]):
        strength = 1 if cluster == level else .62
        x += strength*envelope(t, at, .0007, .065)*(.45*body+.25*crack)
        x += strength*(.46+.3*level)*envelope(t, at+.006, .0024, .094+.021*level)*(
            tone(t, 60+160*np.exp(-np.maximum(0,t-at)*42)) + .48*tone(t, 152-level*12))
        for j in range(8+level*6):
            p = at+.23*rng.random()**2
            freq = rng.uniform(1050, 4700)
            local = t[max(0,int(p*rate)):int((p+.22)*rate)]
            idx = slice(int(p*rate),int(p*rate)+len(local))
            x[idx] += strength*rng.uniform(.35,.88)*(
                (crack[idx]+.24*chink[idx])*envelope(local,p,.00014,rng.uniform(.0014,.008))+
                (.32*tone(local,freq)+.17*tone(local,freq*1.37))*envelope(local,p,.0006,rng.uniform(.012,.057)))
    # Fine shards run down the shell long after the primary fracture.
    for j in range(42+level*21):
        p = .082 + rng.power(.78)*(.75+level*.29)
        idx = slice(int(p*rate),int((p+.25)*rate))
        dt = t[idx]-p
        g = rng.uniform(.026,.146)*np.exp(-p*.95)
        f = rng.uniform(1680,5320)
        x[idx] += g*(tone(dt,f)+.52*tone(dt,f*1.59)+.28*chink[idx])*envelope(dt,0,.00025,.039)
    x += (.085+.025*level)*body*envelope(t,.004,.05,.45)
    x += .039*envelope(t,.045,.019,.47)*tone(t,2912-61*t)
    export(name, echo(np.tanh(x*1.52), .034+.012*level,.29))

t = seconds(1.54)
draw = envelope(t,.012,.29,.32)
release = envelope(t,.77,.027,.22)
x = draw*(band(t,581,164)+.37*band(t,1760,390)+.52*tone(t,97+12*np.sin(6*t)))
x += release*(.51*band(t,239,69)+.16*band(t,1080,230))
for p in (.032,.775,.84,.987,1.06,1.109,1.22):
    x += .34*envelope(t,p,.001,.025)*tone(t,250+rng.uniform(100,800)*np.exp(-np.maximum(0,t-p)*65))
export("Regulator",echo(x,.036,.2))

t = seconds(3.8)
x = 0
for freq, pos in [(56,.1),(108,.31),(244,.212),(371,.625),(422,1.18),(704,1.41)]:
    y = freq*(.94+.13*np.exp(-((t-1.22)/.82)**2)+.009*np.sin(t*19)+.003*np.sin(t*57))
    x += envelope(t,pos,.21,.83)*(tone(t,y)+.17*band(t,freq,14))*(70/freq)**.41
export("HullStress",echo(x,.235,.54))

t = seconds(.95)
x = sum(envelope(t,p,.009,.088) for p in (.038,.247,.461))
export("CrushAlarm",echo(x*(tone(t,372)+.42*tone(t,502)+.08*band(t,612,135)),.037,.24))

t = seconds(5.8)
hz = 47+86*np.exp(-((t-1.07)/.46)**2)+19*np.exp(-t)+3*np.sin(19*t)
x = sum(tone(t,hz*k)/k**.82 for k in (1,1.48,2,3,4,7))
x = (x+.78*band(t,169,65))*(.79+.21*np.sin(127*t))*envelope(t,.41,.28,1.06)
for p in (.025,.28,.493,.612,.709,.79):
    x += .82*envelope(t,p,.001,.052)*tone(t,522+806*np.exp(-np.maximum(0,t-p)*89))
export("DeepCall",echo(np.tanh(x*1.53),.482,.51))

t = seconds(1.93)
freq = 624+731*np.exp(-((t-.237)/.195)**2)+94*np.sin(39*t)+31*np.sin(117*t)
x = (tone(t,freq)+.44*tone(t,1.71*freq)+.23*band(t,1440,450))
x *= envelope(t,.03,.042,.36)+.54*envelope(t,.55,.038,.179)
x += .57*sum(envelope(t,p,.004,.076) for p in (.04,.175,.344,.45,.76))*band(t,184,109)
export("Distress",echo(x,.183,.32))

t = seconds(2.9)
x = (tone(t,832-44*t)+.36*tone(t,1663-90*t))*envelope(t,.027,.008,.29)
export("Sounding",echo(x+.53*tone(t,107)*envelope(t,.003,.005,.118),.34,.46))
t = seconds(.61)
export("EchoBlip",echo(tone(t,1080-109*t)*envelope(t,.02,.006,.078),.114,.33))

t = seconds(3.26)
air = band(t,2240,806)
x = np.zeros_like(t)
for p, formant, hiss in [(.1,740,.5),(.44,430,.17),(.68,880,.19),(1.31,620,.12),(1.69,420,.7),(2.12,590,.14)]:
    breath = band(t,formant,82)+.39*band(t,formant+962,135)
    x += envelope(t,p,.046,.114)*(breath+.074*tone(t,114+3*np.sin(38*t))) + hiss*envelope(t,p-.06,.013,.11)*air
export("Whisper",echo(x,.117,.41))
t = seconds(1.42)
x = (.29*band(t,2470,980)+tone(t,92+950*np.exp(-t*9)))*envelope(t,.012,.006,.226)
export("ShortCircuit",x*(.64+.32*np.sign(np.sin(168*t)))+band(t,72,23)*envelope(t,.088,.016,.184))

