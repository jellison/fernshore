#!/usr/bin/env python3
"""Run the real game as a solo player, dedicated host and guest with isolated saves."""
from pathlib import Path
import json, os, subprocess, tempfile, socket, time

EXE=os.environ.get('FERN_EXE')
base=([EXE, '--headless'] if EXE else [os.environ.get('GODOT','godot'),'--headless','--path',str(Path(__file__).resolve().parents[1]/'Game')])+['--','--starter-fixture','--loopback']

def run(folder,*args):
    result=subprocess.run(base+[f'--save-dir={folder}',*args],timeout=75,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
    print(result.stdout,flush=True)
    if result.returncode or 'ERROR:' in result.stdout or 'FAIL ' in result.stdout:
        raise RuntimeError(f'Game check failed ({result.returncode})')

def load(folder,seed=417):
    return json.loads((folder/f'coast-{seed}.json').read_text())['State']

with tempfile.TemporaryDirectory(prefix='fernshore-play-') as tmp:
    path=Path(tmp)
    solo=path/'solo'
    run(solo,'--seed=417','--probe=solo')
    before=load(solo)
    run(solo,'--probe=resume')
    after=load(solo)
    assert before['Frame']['Dino']['Rider']==after['Frame']['Users'][0]['Id']
    assert before['Frame']['Dino']['Id']==after['Frame']['Dino']['Id']
    assert before['World']==after['World'] and before['Terrain']==after['Terrain'] and before['Camp']==after['Camp']
    print('PASS  IDs, timber and terrain match between separate solo processes',flush=True)
    with socket.socket() as probe:
        probe.bind(('127.0.0.1',0))
        port=probe.getsockname()[1]
    server=path/'dedicated'
    guest=path/'visitor'
    stop=path/'stop'
    log=path/'server.txt'
    with log.open('w') as out:
        proc=subprocess.Popen(base+['--dedicated',f'--port={port}',f'--save-dir={server}',f'--stop-file={stop}'],stdout=out,stderr=subprocess.STDOUT)
        try:
            # A release export can buffer redirected console output until shutdown.
            # Wait for the actual listener before starting the guest.
            for _ in range(1200):
                if proc.poll() is not None:raise RuntimeError(log.read_text())
                try:
                    with socket.create_connection(('127.0.0.1',port),timeout=1):
                        break
                except ConnectionRefusedError:
                    time.sleep(.05)
            else:raise TimeoutError(log.read_text())
            run(guest,'--join=127.0.0.1','--seed=932',f'--port={port}','--probe=guest')
        finally:
            stop.touch()
            try:proc.wait(timeout=15)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait()
                raise
            print(log.read_text())
    assert proc.returncode==0 and 'ERROR:' not in log.read_text()
    assert load(server)['Camp']['TimberLeft']==40 and load(server)['Terrain']
    assert set(load(server)["Field"]["Discoveries"]) == {"wood", "stone"}
    bag = load(server)["Frame"]["Users"][0]["Bag"]
    assert bag["wood"] == 2 and bag["hammer"] == bag["hoe"] == 1
    assert load(guest,932)["Field"]["Discoveries"] == []
    assert load(guest,932)['Camp']['TimberLeft']==44 and not (guest/'coast-417.json').exists()
    print('PASS  Guest edited the host coast without importing it into local saves',flush=True)
