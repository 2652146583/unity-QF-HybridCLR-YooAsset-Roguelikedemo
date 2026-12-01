"""Original deterministic score/sound design. Python 3 + NumPy; no sampled recordings.
Run from Assets: python Editor/Audio/ComposeCardboardAudio.py
"""
from pathlib import Path
import json
import wave
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Art/Audio'
SR=22050
RNG=np.random.default_rng(271829)
TAU=2*np.pi
manifest=[]

def time(seconds): return np.arange(round(seconds*SR))/SR
def hz(note): return 440*2**((note-69)/12)
def noise(seconds,low=250,high=6500):
    n=round(seconds*SR)
    raw=RNG.normal(0,1,n)
    spec=np.fft.rfft(raw);freq=np.fft.rfftfreq(n,1/SR)
    spec*=np.minimum(1,freq/max(low,1))**3*np.exp(-(freq/high)**4)
    v=np.fft.irfft(spec,n=n)
    return v/(np.std(v)+1e-9)*.25
def edge(v,attack=.003,release=.015):
    v=v.copy();a=min(len(v),round(attack*SR));r=min(len(v),round(release*SR))
    v[:a]*=np.linspace(0,1,a);v[-r:]*=np.linspace(1,0,r)
    return v
def pluck(note,seconds=.45,kind='toy'):
    t=time(seconds);f=hz(note)
    if kind=='bass':
        v=np.sin(TAU*f*t)*np.exp(-t*7)+.22*np.sin(TAU*f*2*t)*np.exp(-t*13)
    elif kind=='cap':
        v=sum(a*np.sin(TAU*f*k*t)*np.exp(-t*d) for k,a,d in [(1,1,12),(2.71,.25,23),(4.13,.08,35)])
    else:
        v=sum(a*np.sin(TAU*f*k*t+(.02*np.sin(TAU*5*t)))*np.exp(-t*d) for k,a,d in [(1,1,6),(2,.31,13),(3.003,.12,20),(6.02,.04,32)])
        v+=noise(seconds,1200,5000)*np.exp(-t*100)*.12
    return edge(v)
def drum(seconds=.22,tone=92):
    t=time(seconds);phase=TAU*(tone*t+25*(1-np.exp(-t*45))/45)
    v=.7*np.sin(phase)*np.exp(-t*24)+noise(seconds,180,3000)*np.exp(-t*40)*.65
    return edge(v,.001,.02)
def brush(seconds=.14):
    t=time(seconds)
    return edge(noise(seconds,1400,6500)*np.exp(-t*23),.003,.02)
def mix(events,seconds,loop=False):
    v=np.zeros(round(seconds*SR))
    for start,signal,gain in events:
        at=round(start*SR)
        for begin in range(0,len(signal),len(v)):
            fragment=signal[begin:begin+len(v)]*gain
            pos=(at+begin)%len(v)
            if loop:
                first=min(len(fragment),len(v)-pos);v[pos:pos+first]+=fragment[:first]
                v[:len(fragment)-first]+=fragment[first:]
            elif at+begin<len(v):
                count=min(len(fragment),len(v)-at-begin);v[at+begin:at+begin+count]+=fragment[:count]
    return v
def finish(v,peak=.72):
    v=v-np.mean(v)
    return v*peak/max(np.max(np.abs(v)),.01)
def save(name,v,folder,loop=False,description=''):
    v=finish(v,.65 if folder=='SFX' else .72)
    if not loop:v=edge(v)
    path=OUT/folder/(name+'.wav');path.parent.mkdir(parents=True,exist_ok=True)
    pcm=np.round(v*32767).astype('<i2')
    with wave.open(str(path),'wb') as w:w.setparams((1,2,SR,len(v),'NONE','not compressed'));w.writeframes(pcm.tobytes())
    manifest.append(dict(name=name,path=str(path.relative_to(ROOT)).replace('\\','/'),seconds=len(v)/SR,
        channels=1,sampleRate=SR,pcmBytes=len(v)*2,decodedFloatBytes=len(v)*4,fileBytes=path.stat().st_size,
        peakDb=float(20*np.log10(max(abs(v).max(),1e-10))),rmsDb=float(20*np.log10(np.sqrt(np.mean(v*v))+1e-10)),
        loop=loop,boundaryStep=float(abs(v[0]-v[-1])),description=description))
    return v

# A memorable five-note cardboard marching motif, reharmonised over C6 / Am7 / F6 / Gsus.
# Pitched pencil-box plucks, bottle-cap bells, rubber bass and paper-brush percussion.
CHORDS=[[48,52,55,57],[45,48,52,55],[41,45,48,50],[43,47,50,52]]
MELODY=[[76,79,81,79,76,74,72,74],[76,79,84,81,79,76,74,72],
        [77,81,84,81,79,77,76,74],[74,79,83,81,79,76,74,79],
        [84,81,79,76,79,81,79,74],[81,79,76,72,76,79,81,79],
        [81,84,86,84,81,79,77,76],[79,76,74,71,74,76,79,74]]
def score(style,bars):
    beat=.5;events=[]
    for bar in range(bars):
        chord=CHORDS[(bar//2)%4];base=bar*2
        # offbeat chord ticks alternate against a warm bass ostinato
        for b in range(4):
            events.append((base+b*beat,pluck(chord[0]-(12 if style=='danger' else 0),.45,'bass'),.20 if style=='menu' else .30))
            for n in chord[1:]:events.append((base+b*beat+.25,pluck(n+12,.34),.035 if style=='menu' else .06))
            if style!='menu' or b%2==0:events.append((base+b*beat,drum(tone=100 if b%2==0 else 151),.22 if style=='menu' else .33))
            events.append((base+b*beat+.25,brush(.1),.12 if style=='menu' else .22))
            if style=='danger':events.append((base+b*beat+.375,brush(.07),.15))
        melody=MELODY[bar%8]
        for i,n in enumerate(melody):
            if style=='menu' and i in (3,6):continue
            if style=='battle' and bar in (3,7,11,15) and i>5:continue
            # Leave space for shooting; answer phrases in upper bottle-cap register.
            delay=.025 if i%2 else 0
            events.append((base+i*.25+delay,pluck(n,.58,'cap' if style=='menu' else 'toy'),.115 if style=='danger' else .14))
        if style=='danger':
            for i in range(8):events.append((base+i*.25,pluck(chord[i%4]+24,.2,'cap'),.045))
        if bar%4==3 and style!='menu':
            for i in range(3):events.append((base+1.625+i*.125,drum(.13,145+i*24),.13))
    # Circular accumulation of release tails creates a proper sample-accurate loop.
    return mix(events,bars*2,True)

menu=save('CK_Music_DeskParade',score('menu',8),'Music',True,'桌角集结：瓶盖钟琴、轻拨弦与纸刷，120 BPM，8小节')
battle=save('CK_Music_CrayonMarch',score('battle',16),'Music',True,'蜡笔行军：16小节原创动机变奏、纸盒军鼓、橡皮低音，120 BPM')
danger=save('CK_Music_LastPaperWall',score('danger',8),'Music',True,'最后一道纸墙：同调同速，增加瓶盖切分与急促纸刷')

fx={}
for i in range(3):
    t=time(.14);f=390+i*37
    v=np.sin(TAU*(f*t-140*t*t))*np.exp(-t*45)*.65+noise(.14,1200,7000)*np.exp(-t*70)*.4
    fx['CK_Shot_'+str(i+1)]=save('CK_Shot_'+str(i+1),v,'SFX',description='蜡笔弹响变体：木质短击和细小纸屑声')
for i in range(2):
    t=time(.13);v=drum(.13,260+i*53)*.5+noise(.13,800,6000)*np.exp(-t*33)
    fx['CK_Hit_'+str(i+1)]=save('CK_Hit_'+str(i+1),v,'SFX',description='纸片命中轻拍，避免连续射击刺耳')
    t=time(.3);v=noise(.3,450,6500)*np.exp(-t*14)*(1+.5*np.sin(TAU*37*t))+pluck(79+i*3,.3,'cap')*.3
    fx['CK_EnemyPop_'+str(i+1)]=save('CK_EnemyPop_'+str(i+1),v,'SFX',description='敌人折纸散开，纸裂与瓶盖小落点')
fx['CK_TankShot']=save('CK_TankShot',mix([(0,drum(.25,68),1),(.02,pluck(48,.28,'bass'),.35)],.32),'SFX',description='橡皮坦克：低沉盒筒弹响')
fx['CK_BaseHit']=save('CK_BaseHit',mix([(0,drum(.4,57),1),(.02,brush(.25),.5),(.045,drum(.26,95),.25)],.45),'SFX',description='基地挨打：空心纸箱受击与松散纸板振动')
t=time(.46);sweep=np.sin(TAU*(220*t+1600*t*t))*np.sin(np.pi*t/.46)**1.4
fx['CK_SkillDraw']=save('CK_SkillDraw',noise(.46,900,6500)*np.sin(np.pi*t/.46)*.9+sweep*.12,'SFX',description='范围提示：蜡笔画圈，翻纸颗粒与上扬短音')
t=time(.18);fx['CK_SkillSwing']=save('CK_SkillSwing',noise(.18,350,5500)*np.sin(np.pi*t/.18)**1.2,'SFX',description='释放：印章下挥的纸片掠风')
fx['CK_SkillStamp']=save('CK_SkillStamp',mix([(0,drum(.42,48),1),(.006,drum(.22,148),.5),(.03,noise(.45,1200,6000)*np.exp(-time(.45)*9),.55),(.06,pluck(60,.45,'cap'),.18)],.58),'SFX',description='命中：厚纸板盖章重击与纸屑飞溅')
fx['CK_Splash']=save('CK_Splash',mix([(0,brush(.2),1),(0,drum(.17,200),.4)],.23),'SFX',description='颜料开花：短促软弹与泼洒')
fx['CK_Click']=save('CK_Click',mix([(0,pluck(84,.1,'cap'),.4),(0,drum(.07,530),.25)],.12),'SFX',description='按钮：瓶盖轻点')
fx['CK_CardDeal']=save('CK_CardDeal',edge(noise(.17,1600,7000)*np.sin(np.pi*time(.17)/.17)**2),'SFX',description='卡牌入场：纸卡轻滑')
fx['CK_CardPick']=save('CK_CardPick',mix([(0,drum(.18,185),.25),(0,pluck(84,.32,'cap'),.7),(.07,pluck(91,.38,'cap'),.5)],.5),'SFX',description='选中：卡纸轻扣和双音确认')
def phrase(notes,step,seconds):return mix([(i*step,pluck(n,.55,'cap'),.7) for i,n in enumerate(notes)],seconds)
fx['CK_LevelUp']=save('CK_LevelUp',phrase([72,76,79,84],.075,.75),'SFX',description='升级：四音瓶盖上行，与主旋律同调')
fx['CK_Wave']=save('CK_Wave',mix([(0,pluck(60,.28,'cap'),.4),(.13,pluck(67,.28,'cap'),.5),(.25,drum(.3,85),.6)],.6),'SFX',description='敌军增强：两声玩具号角式提示加纸盒鼓')
fx['CK_Start']=save('CK_Start',phrase([60,67,72,79],.09,.9),'SFX',description='开战：瓶盖上行小号令')
fx['CK_Pause']=save('CK_Pause',phrase([79,72],.07,.45),'SFX',description='暂停：两音收起')
fx['CK_Resume']=save('CK_Resume',phrase([72,79],.07,.45),'SFX',description='继续：两音展开')
fx['CK_Win']=save('CK_Win',mix([(0,phrase([72,76,79,84,79,84],.14,1.6),.8),(.65,pluck(60,1.1),.4),(.65,pluck(64,1.1),.3),(.65,pluck(67,1.1),.25)],1.9),'SFX',description='胜利：原创纸箱乐队小终止式')
fx['CK_Lose']=save('CK_Lose',mix([(0,phrase([76,74,71,67],.19,1.3),.6),(.6,drum(.4,49),.4)],1.5),'SFX',description='失败：轻诙谐下行和瘪纸盒收尾')
preview=mix([(0,menu[:SR*4],.7),(4,battle[:SR*8],.7),(12,danger[:SR*8],.65),
    (5,fx['CK_Shot_1'],.35),(5.5,fx['CK_Shot_2'],.35),(6,fx['CK_BaseHit'],.5),
    (8,fx['CK_SkillDraw'],.5),(8.46,fx['CK_SkillSwing'],.5),(8.58,fx['CK_SkillStamp'],.75),
    (10,fx['CK_LevelUp'],.6),(10.3,fx['CK_CardDeal'],.6),(10.8,fx['CK_CardPick'],.65),
    (20,fx['CK_Win'],.65)],22)
save('CK_Audio_Showcase',preview,'Editor',description='试听拼接：菜单4秒、战斗8秒、危急8秒与代表音效；不参与运行时')
report={'authoring':'Original deterministic additive/modal/noise synthesis and original score; no third-party recordings, no AI audio provider',
    'seed':271829,'bpm':120,'key':'C major / A minor pentatonic','assets':manifest,
    'runtimePCMBytes':sum(m['pcmBytes'] for m in manifest if '/Editor/' not in m['path']),
    'runtimeFloatDecodeBytes':sum(m['decodedFloatBytes'] for m in manifest if '/Editor/' not in m['path'])}
(ROOT/'Art/Documentation/AudioManifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'clips':len(manifest)-1,'runtimePCMBytes':report['runtimePCMBytes'],'peakMaxDb':max(m['peakDb'] for m in manifest),'output':str(OUT)},ensure_ascii=False))
