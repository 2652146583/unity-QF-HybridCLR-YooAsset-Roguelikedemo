"""Signal checks for source WAVs; no claim of perceptual listening or platform profiling."""
import json
import wave
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[2]
manifest=json.loads((root/'Art/Documentation/AudioManifest.json').read_text(encoding='utf-8'))
rows=[]
for entry in manifest['assets']:
    with wave.open(str(root/entry['path']),'rb') as stream:
        assert stream.getnchannels()==1 and stream.getframerate()==22050 and stream.getsampwidth()==2
        data=np.frombuffer(stream.readframes(stream.getnframes()),'<i2').astype(np.float64)/32768
    peak=float(np.max(np.abs(data)));rms=float(np.sqrt(np.mean(data**2)));step=float(abs(data[-1]-data[0]))
    assert np.isfinite(data).all() and 0.02<peak<.8 and rms>.002
    assert len(data)==round(entry['seconds']*22050)
    if entry['loop']: assert step<.004 and entry['seconds']%2==0
    else: assert abs(data[0])<.0001 and abs(data[-1])<.0001
    rows.append(dict(name=entry['name'],peak=peak,rms=rms,dc=float(np.mean(data)),loop=entry['loop'],boundaryStep=step,passed=True))
result={'passed':True,'count':len(rows),'method':'Read all 16-bit WAV sample buffers: finite, mono/22050, non-clipping, non-silent, exact duration, loop boundary/one-shot fades','clips':rows}
(root/'Art/Documentation/AudioSignalValidation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS',len(rows),'WAV files; all source signals non-clipping and non-silent')
