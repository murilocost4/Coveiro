# Gera todos os sons do jogo por síntese (numpy + scipy). Uso: python3 gerar_sons.py ../Assets/_Project/Resources/Audio
import numpy as np, os, sys
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io import wavfile
SR=44100
rng=np.random.default_rng(7)
OUT=sys.argv[1]
os.makedirs(OUT,exist_ok=True)

def t_(d): return np.arange(int(round(SR*d)))/SR
def noise(d): return rng.standard_normal(int(round(SR*d)))
def bp(x,lo,hi,o=2): return sosfilt(butter(o,[lo,hi],'band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return sosfilt(butter(o,f,'low',fs=SR,output='sos'),x)
def hp(x,f,o=2): return sosfilt(butter(o,f,'high',fs=SR,output='sos'),x)
def env(n,a,d,curve=3):
    e=np.ones(n); A=int(a*SR); 
    if A>0: e[:A]=np.linspace(0,1,A)
    rest=n-A
    e[A:]=np.exp(-np.linspace(0,curve,rest))
    return e
def reverb(x,size=1.2,mix=0.25,damp=4000):
    ir=noise(size)*np.exp(-np.linspace(0,7,int(round(SR*size))))
    ir=lp(ir,damp); ir/=np.abs(ir).sum()**0.5*8
    wet=fftconvolve(x,ir)[:len(x)+int(round(SR*size*0.6))]
    dry=np.concatenate([x,np.zeros(len(wet)-len(x))])
    return dry*(1-mix)+wet*mix
def norm(x,peak=0.85):
    m=np.max(np.abs(x))+1e-9; return x/m*peak
def fade(x,fi=0.005,fo=0.02):
    n=len(x); a=int(fi*SR); b=int(fo*SR)
    if a: x[:a]*=np.linspace(0,1,a)
    if b: x[-b:]*=np.linspace(1,0,b)
    return x
def save(name,x,peak=0.85):
    x=norm(fade(norm(x,peak),0.001),peak); wavfile.write(os.path.join(OUT,name+'.wav'),SR,(x*32767).astype(np.int16)); print(name, round(len(x)/SR,2))

def sweep_noise(d,f0,f1,q=0.5):
    n=int(round(SR*d)); x=noise(d); out=np.zeros(n); blk=512
    fs=np.geomspace(f0,f1,n//blk+1)
    for i in range(0,n,blk):
        f=fs[i//blk]; seg=x[max(0,i-2048):i+blk]
        y=bp(seg,max(40,f*(1-q)),min(SR/2-100,f*(1+q)))
        out[i:i+blk]=y[-len(out[i:i+blk]):]
    return out
def whoosh(d,f0,f1,peak_at=0.4):
    n=int(round(SR*d)); x=sweep_noise(d,f0,f1)
    tt=np.linspace(0,1,n); e=np.where(tt<peak_at,(tt/peak_at)**2,np.exp(-(tt-peak_at)*6))
    return x*e

# --- golpes
for i,(f0,f1) in enumerate([(500,2200),(600,2600)],1):
    save(f'swing_light_{i}', reverb(whoosh(0.22,f0,f1,0.45),0.4,0.12))
save('swing_heavy_1', reverb(whoosh(0.42,250,1400,0.55)+0.4*whoosh(0.42,120,500,0.6),0.6,0.15))
save('enemy_swing_1', reverb(whoosh(0.35,200,1100,0.5),0.5,0.15))

def thump(d,f,decay=18):
    tt=t_(d); ph=2*np.pi*np.cumsum(f*np.exp(-tt*8)+f*0.5)/SR
    return np.sin(ph)*np.exp(-tt*decay)
for i in (1,2):
    x=thump(0.3,90+i*15,16)*1.0+lp(noise(0.3),3000)*np.exp(-t_(0.3)*40)*0.6+bp(noise(0.3),1500,5000)*np.exp(-t_(0.3)*80)*0.5
    save(f'hit_flesh_{i}', reverb(x,0.3,0.1))
def modes(d,freqs,decays,amps):
    tt=t_(d); return sum(a*np.sin(2*np.pi*f*tt)*np.exp(-tt*k) for f,k,a in zip(freqs,decays,amps))
for i in (1,2):
    m=modes(0.25,[700+i*60,1250+i*90,2100,3300],[30,40,55,70],[1,0.7,0.5,0.3])
    x=m*0.6+bp(noise(0.25),1500,6000)*np.exp(-t_(0.25)*60)+thump(0.25,110,20)*0.6
    save(f'hit_bone_{i}', reverb(x,0.3,0.12))
tt=t_(0.35)
grunt=lp(np.sign(np.sin(2*np.pi*(140-60*tt)*tt)),900)*env(len(tt),0.01,0.3,4)*0.5
save('player_hurt_1', reverb(thump(0.35,80,14)+grunt+bp(noise(0.35),400,1200)*env(len(tt),0.005,0.2,6)*0.4,0.3,0.1))
save('dodge_1', reverb(whoosh(0.3,300,900,0.3)*0.8+bp(noise(0.3),2000,6000)*env(int(round(SR*0.3)),0.02,0.2,5)*0.15,0.3,0.1))
# gole
x=np.zeros(int(round(SR*0.75)))
for k,s in enumerate([0.05,0.3,0.52]):
    tt=t_(0.12); b=np.sin(2*np.pi*(180+500*tt+k*20)*tt)*np.exp(-tt*25)
    i=int(s*SR); x[i:i+len(b)]+=b
save('drink_1', reverb(lp(x,1500),0.25,0.1))
# lanterna
click=bp(noise(0.03),2000,7000)*np.exp(-t_(0.03)*200)
fwe=np.concatenate([np.linspace(0,1,int(round(SR*0.15))),np.exp(-np.linspace(0,4,int(round(SR*0.35))))]); fw=lp(noise(len(fwe)/SR),900)[:len(fwe)]; fw=fw*fwe[:len(fw)]
save('lantern_on_1', np.pad(click,(0,len(fw)-len(click)))+0.7*fw)
pf=np.pad(click,(0,int(round(SR*0.3)))); puff=lp(noise(len(pf)/SR+0.01),600)[:len(pf)]; save('lantern_off_1', pf+0.5*puff*np.exp(-np.linspace(0,8,len(pf))))
# esqueleto grita
tt=t_(0.9); f=420+260*np.sin(np.pi*np.minimum(tt/0.9,1))+25*np.sin(2*np.pi*9*tt)
saw=2*((np.cumsum(f)/SR)%1)-1
x=bp(saw,500,2600)*np.sin(2*np.pi*73*tt)*0.8+bp(noise(0.9),1500,5000)*0.35
save('alert_scream_1', reverb(x*env(len(tt),0.05,0.85,2.5),0.9,0.3))
# ossos caindo
x=np.zeros(int(round(SR*1.0)))
for k in range(28):
    s=int((k/28)**1.5*0.85*SR+rng.integers(0,2000)); m=modes(0.08,[rng.uniform(900,2600),rng.uniform(2600,4200)],[60,90],[1,0.5])
    x[s:s+len(m)]+=m*rng.uniform(0.3,1)*(1-k/40)
save('bone_rattle_1', reverb(x+thump(1.0,70,10)*0.5,0.5,0.15))
# Viúva
tt=t_(1.8); x=np.zeros(len(tt))
for det,base in [(0,330),(3,333),(-4,327),(7,495)]:
    f=base+det+120*np.sin(np.pi*np.minimum(tt/1.8,1))+8*np.sin(2*np.pi*6*tt)
    x+=2*((np.cumsum(f)/SR)%1)-1
x=bp(x,600,1100)*0.6+bp(x,1800,3200)*0.4+bp(noise(1.8),1000,6000)*0.4
save('widow_scream_1', reverb(x*env(len(tt),0.15,1.6,2.2),1.6,0.4))
x=whoosh(0.8,3000,300,0.85)[::-1]+0.3*modes(0.8,[1320,1980,2640],[3,4,5],[1,.6,.4])*np.linspace(0,1,int(round(SR*0.8)))
save('widow_teleport_1', reverb(x,0.9,0.35))
save('widow_charge_1', reverb(whoosh(0.7,120,700,0.3)+0.5*thump(0.7,60,6),0.6,0.2))
# sinos
def bell(d,f0,decay=1.0,partials=((0.5,1,1.2),(1,1,1),(1.19,0.7,1.4),(1.5,0.5,1.7),(2.0,0.6,2.0),(2.51,0.35,2.6),(2.66,0.3,3.0),(3.01,0.25,3.4),(4.1,0.15,4.5))):
    tt=t_(d); x=np.zeros(len(tt))
    for r,a,k in partials: x+=a*np.sin(2*np.pi*f0*r*tt+rng.uniform(0,6))*np.exp(-tt*k*decay)
    return x*np.minimum(1,tt*400)
save('altar_rest_1', reverb(bell(3.0,660,1.1)*0.7+bell(3.0,990,1.3)*0.4,1.8,0.35))
save('bell_toll_1', reverb(bell(7.0,110,0.35)+0.3*bell(7.0,220,0.5),2.5,0.4))
save('revive_1', reverb(sum(bell(1.4,f,2.0)*0.4 for f in (523,659,784)),1.2,0.3))
x=thump(0.6,60,9)
hb=np.zeros(int(round(SR*1.6))); hb[:len(x)]+=x
for s in (0.75,1.0): 
    b=thump(0.25,50,22)*0.6; i=int(s*SR); hb[i:i+len(b)]+=b
save('downed_1', reverb(hb,0.6,0.15))
save('ui_click_1', bp(noise(0.04),1500,5000)*np.exp(-t_(0.04)*120)+modes(0.04,[1800],[90],[0.5]))

# --- loops (sem emenda: as pontas se cruzam)
def loopify(x,xf=2.0):
    n=int(round(SR*xf)); head=x[:n]; tail=x[-n:]; w=np.linspace(0,1,n)
    body=x[n:-n].copy(); start=tail*(1-w)+head*w
    return np.concatenate([start,body])
d=24; tt=t_(d+2)
wind=lp(np.cumsum(noise(d+2))*0.02,700); wind=hp(wind,60)
lfo=0.55+0.45*np.sin(2*np.pi*tt/7.3)*np.sin(2*np.pi*tt/11.1+1)
gust=bp(noise(d+2),300,1200)*(0.5+0.5*np.sin(2*np.pi*tt/5.7))**3*0.25
save('amb_wind', loopify(wind*lfo+gust,2.0), 0.6)

# caixinha de música (tema de Lia) — lá menor, 72 bpm
beat=60/72; melody=[(69,1),(72,1),(76,2),(74,1),(72,1),(71,2),(69,1),(71,1),(72,1),(74,1),(76,3),(0,1),
                    (77,1),(76,1),(74,2),(72,1),(71,1),(69,2),(68,1),(69,1),(71,1),(64,1),(69,3),(0,1)]
total=sum(b for _,b in melody)*beat
x=np.zeros(int(round(SR*(total+3))))
pos=0.0
for note,b in melody:
    if note:
        f=440*2**((note-69)/12); tone=bell(2.2,f,2.2,((1,1,1),(2,0.35,2),(3,0.12,3),(4.2,0.08,4)))
        i=int(pos*SR); x[i:i+len(tone)]+=tone*0.5
        # baixo a cada compasso
    pos+=b*beat
bars=int(total/(beat*4))
for k in range(bars):
    root=[45,41,43,40][k%4]; f=440*2**((root-69)/12)
    tone=bell(beat*4,f,1.0,((1,1,0.8),(2,0.3,1.5)))*0.35; i=int(k*beat*4*SR); x[i:i+len(tone)]+=tone
x=reverb(x,2.2,0.45)
n=int(round(SR*total)); loop=x[:n].copy(); tail=x[n:n+int(round(SR*2))]; loop[:len(tail)]+=tail
save('music_house', loop, 0.55)

# música do chefe: drone grave + tambor + cordas em segunda menor, 96 bpm, 8 compassos
bpm=96; beat=60/bpm; bars=8; total=bars*4*beat; tt=t_(total)
drone=np.zeros(len(tt))
for f,a in [(36.7,1),(73.4,0.6),(77.8,0.35),(110,0.3)]:
    drone+=a*(2*((f*tt+rng.uniform())%1)-1)
drone=lp(drone,380)*(0.8+0.2*np.sin(2*np.pi*tt/(beat*8)))
strings=np.zeros(len(tt))
for f in (293.7,311.1,440,466.2):
    for det in (-0.6,0,0.7):
        strings+=2*(((f+det)*tt+rng.uniform())%1)-1
strings=bp(strings,300,2200)*(0.5+0.5*np.sin(2*np.pi*tt*7))*0.08  # trêmulo
strings*=np.clip(np.sin(np.pi*(tt%(beat*16))/(beat*16)),0,1)
drum=np.zeros(len(tt))
pattern=[0,1.5,2,3, 0,0.75,1.5,2,3,3.5]
for bar in range(bars):
    for p in (pattern[:4] if bar%2==0 else pattern[4:]):
        i=int((bar*4+p)*beat*SR); k=thump(0.5,55,9)*(1.0 if p==0 else 0.6)
        drum[i:i+len(k)]+=k[:len(drum)-i]
    i=int((bar*4+3.75)*beat*SR); s=hp(noise(0.2),2000)*np.exp(-t_(0.2)*30)*0.15; drum[i:i+len(s)]+=s[:len(drum)-i]
mix=drone*0.5+strings+drum*0.9
mix=reverb(mix,1.5,0.25)
n=len(tt); loop=mix[:n].copy(); tail=mix[n:]; loop[:len(tail)]+=tail
save('music_boss', loop, 0.7)
