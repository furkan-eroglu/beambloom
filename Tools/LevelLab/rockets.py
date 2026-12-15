"""Rocket + ice levels on top of beams. Extra pieces: ('R',dir) rocket, ('I',need) frozen flower.
Before launch both stop light (beams's solver already treats unknown pieces that way). A beam reaching a rocket
launches it: its cell empties and the first frozen flower on its line thaws into ('F',need)."""
import random, pickle, itertools
import beams
from beams import *

def post(lv):
    return {c:(('F',p[1]) if p[0]=='I' else p) for c,p in lv.items() if p[0]!='R'}
def target(lv,c):
    d=DIRS[lv[c][1]]; x,y=c
    while True:
        x+=d[0]; y+=d[1]
        if not INB(x,y): return None
        q=lv.get((x,y))
        if q and q[0]=='I': return (x,y)
def can_hit(lv,cell):
    """Some mirror setting sends a beam into cell."""
    pt=partners(lv); src=[(c,p) for c,p in lv.items() if p[0]=='S']
    found=[False]
    def trace(i,x,y,d,asg,seen):
        if found[0]: return
        while True:
            x+=d[0]; y+=d[1]
            if not INB(x,y): return nxt(i+1,asg)
            if (x,y)==cell: found[0]=True; return
            q=lv.get((x,y))
            if q is None: continue
            if q[0]=='M':
                if (x,y,d) in seen: return nxt(i+1,asg)
                opts=[asg[(x,y)]] if (x,y) in asg else ([0,1,2,3] if q[2] else [q[1]])
                for s in opts:
                    a=dict(asg); a[(x,y)]=s; nd=reflect(s,d)
                    if nd is None: nxt(i+1,a)
                    else: trace(i,x,y,nd,a,seen|{(x,y,d)})
                    if found[0]: return
                return
            if q[0]=='P':
                if (x,y) not in pt or (x,y,d) in seen: return nxt(i+1,asg)
                seen=seen|{(x,y,d)}; x,y=pt[(x,y)]; continue
            return nxt(i+1,asg)
    def nxt(i,asg):
        if found[0] or i>=len(src): return
        (x,y),p=src[i]; trace(i,x,y,DIRS[p[1]],asg,frozenset())
    # every beam may be the one: try each as the first so assignments do not hide it
    for k in range(len(src)):
        src=src[k:]+src[:k]; nxt(0,{})
        if found[0]: return True
    return False
def launch_all(lv):
    """Launch rockets as they become reachable. Returns the order, or None if some rocket can never be reached."""
    L=dict(lv); order=[]
    while any(p[0]=='R' for p in L.values()):
        for c in [c for c,p in L.items() if p[0]=='R']:
            if can_hit(L,c):
                t=target(L,c); del L[c]
                if t: L[t]=('F',L[t][1])
                order.append(c); break
        else: return None
    return order
def start_hits(lv):
    st=start_state(lv)
    return [b['end'][1] for b in beams(lv,st).values() if b['end'][0]=='R']

def checklist6(lv):
    P=post(lv); bad,sol=checklist(P)
    for k in ('title','startPortal'): bad.pop(k,None)
    st0=start_state(lv)
    b0=beams(lv,st0)
    rk=[c for c,p in lv.items() if p[0]=='R']; ice=[c for c,p in lv.items() if p[0]=='I']
    fl=[c for c,p in lv.items() if p[0] in 'FI']
    tg=[target(lv,c) for c in rk]
    extra=dict(
        title=title_hits(lv,st0),
        startPortal=[c for c,b in b0.items() if b['portals']],
        startRocket=start_hits(lv),
        rocketEdge=[c for c in rk if c[0] in (0,W-1) or c[1] in (0,H-1)],
        rocketNearF=[(c,f) for c in rk for f in fl if cheb(c,f)<=1],
        rocketAdj=[(c,b) for c in rk for b in lv if b!=c and lv[b][0] in 'MSPBR' and adj4(c,b)],
        iceNear=[(c,f) for f in ice for c in lv if c!=f and cheb(c,f)<=1],
        noTarget=[c for c,t in zip(rk,tg) if t is None],
        sameTarget=['yes'] if len(set(tg))!=len(tg) else [],
        unthawed=[f for f in ice if f not in tg],
        unreachable=['yes'] if launch_all(lv) is None else [],
    )
    bad.update({k:v for k,v in extra.items() if v})
    return bad,sol

def roll_start6(rng,lv,sol,tries=80):
    for _ in range(tries):
        l2=dict(lv)
        for c,p in lv.items():
            if p[0]=='M': l2[c]=('M',(sol[c]-rng.choice([1,2]))%4 if c in sol else rng.randrange(4),True)
        st=start_state(l2)
        if title_hits(l2,st) or start_hits(l2): continue
        if any(b['portals'] for b in beams(l2,st).values()): continue
        if simulate(post(l2),st): continue
        return l2
    return None

def add_rockets(rng,lv,sol,path,n_ice,tries=40):
    """Freeze n_ice flowers and give each a rocket aimed at it."""
    fl=[c for c,p in lv.items() if p[0]=='F']
    if len(fl)<n_ice: return None
    solpath=set()
    for b in beams(lv,{**start_state(lv),**sol}).values(): solpath|=set(b['visited'])
    for _ in range(tries):
        pick=rng.sample(fl,n_ice); L=dict(lv)
        for f in pick: L[f]=('I',L[f][1])
        ok=True
        for f in pick:
            cand=[]
            for d,(dx,dy) in enumerate(DIRS):
                # rocket sits on the far side and flies back toward f
                for k in range(2,W+H):
                    c=(f[0]-dx*k,f[1]-dy*k)
                    if not INB(*c): break
                    if not INSIDE(c) or c in L: continue
                    if any(cheb(c,g)<=1 for g,q in L.items() if q[0] in 'FI'): continue
                    if blocks(L,c,'MSPBR'): continue
                    cand.append((c,d))
            rng.shuffle(cand)
            cand.sort(key=lambda cd:-(cd[0] in solpath)*rng.random())
            placed=False
            for c,d in cand[:12]:
                L2=dict(L); L2[c]=('R',d)
                if target(L2,c)!=f: continue
                L=L2; placed=True; break
            if not placed: ok=False; break
        if not ok: continue
        if launch_all(L) is None: continue
        return L
    return None

def run6(name,spec,tries,seed):
    groups=spec['groups']; rng=random.Random(seed); best=None
    lo,hi,aim=spec['rate']; pairs=spec.get('pairs',[]); npair=len(pairs)
    for i in range(tries):
        g=gen(rng,groups,spec.get('turns',(1,3)),spec.get('decoy',0),spec.get('npass',0),pairs,spec.get('pprob',0.5),spec.get('portal_beams',range(99)))
        if not g: continue
        lv,want,path=g
        if sum(1 for c,p in lv.items() if p[0]=='M' and c not in want)!=spec.get('decoy',0): continue
        sols=solve(lv,8)
        for _ in range(spec.get('stone',0)):
            alts=[s for s in sols if s!=want]
            if not alts: break
            cells=set()
            for a in alts:
                for b in beams(lv,{**start_state(lv),**a}).values(): cells|=set(b['visited'])
            cand=[c for c in cells if beams.okspot(lv,c,path)]; rng.shuffle(cand)
            for c in cand:
                l2=dict(lv); l2[c]=('B',); s2=solve(l2,8)
                if s2 and want in s2 and len(s2)<len(sols): lv=l2; sols=s2; break
            else: break
        if len(sols)!=1 or set(sols[0])!=set(want): continue
        sol=sols[0]
        if npair and not portals_needed(lv): continue
        bad=False; n=search_size(lv)
        for c,p in lv.items():
            if p[0]=='M' and c not in sol:
                l2=dict(lv); del l2[c]
                if search_size(l2)>=n: bad=True; break
        if bad: continue
        nm=sum(1 for p in lv.values() if p[0]=='M')
        ml,mh=spec.get('mirrors',(1,99))
        if not ml<=nm<=mh: continue
        bs=beams(lv,{**start_state(lv),**sol})
        puses=sum(len(b['portals']) for b in bs.values())
        ul,uh=spec.get('uses',(npair,npair))
        if not ul<=puses<=uh: continue
        L=add_rockets(rng,lv,sol,path,spec.get('iced',1))
        if not L: continue
        if len(L)>spec.get('maxpieces',99): continue
        L2=roll_start6(rng,L,sol)
        if not L2: continue
        L=L2
        P=post(L)
        if taps(P,sol)>spec.get('maxtaps',12): continue
        bad_,_=checklist6(L)
        if bad_: continue
        r,near=naive_profile(P,sol,spec.get('orders',60))
        if not lo<=r<=hi or near>spec.get('near',1.0): continue
        solpath=set()
        for b in beams(P,{**start_state(P),**sol}).values(): solpath|=set(b['visited'])
        onpath=sum(1 for c,p in L.items() if p[0]=='R' and c in solpath)
        xs=[c[0] for c in L]; ys=[c[1] for c in L]
        spread=(max(xs)-min(xs))*1.5+(max(ys)-min(ys))
        shared=sum(1 for c in sol if sum(1 for b in bs.values() if c in b['visited'])>=2)
        nb=sum(1 for q in L.values() if q[0]=='B')
        score=-abs(r-aim)*30-near*10+shared*3+spread*0.2-len(L)*0.6+4*nb+5*onpath
        if best is None or score>best[0]:
            best=(score,L,sol,taps(P,sol),nm,n,r)
            pickle.dump(best,open(f'{name}.pkl','wb'))
            print(name,i,'rate',round(r,3),'near',round(near,2),'shared',shared,'uses',puses,'taps',best[3],'mirrors',nm,'rockets on path',onpath,'stones',nb,'pieces',len(L),flush=True)
    return best

# ---- assets: rocket = type 5, frozen flower = type 3 with iced 1 ----
def write(path,lv):
    import os
    name=os.path.splitext(os.path.basename(path))[0]
    out=[beams.HDR.replace('NAME',name)]
    order={'S':0,'M':1,'B':2,'F':3,'I':3,'P':4,'R':5}
    for (x,y),p in sorted(lv.items(),key=lambda kv:(order[kv[1][0]],kv[1][1] if kv[1][0]=='P' else 0,kv[0])):
        typ=order[p[0]]
        out.append(f'''  - type: {typ}
    cell: {{x: {x}, y: {y}}}
    direction: {p[1] if p[0] in 'SR' else 0}
    rotation: {p[1] if p[0]=='M' else 0}
    rotatable: {(1 if p[2] else 0) if p[0]=='M' else 0}
    color: {p[2] if p[0]=='S' else (p[1] if p[0] in 'FI' else 0)}
    pair: {p[1] if p[0]=='P' else 0}
    iced: {1 if p[0]=='I' else 0}''')
    open(path,'w',newline='\n').write('\n'.join(out)+'\n')
def load(path):
    import re
    t=open(path).read(); lv={}
    for m in re.finditer(r'- type: (\d)\s+cell: \{x: (\d+), y: (\d+)\}\s+direction: (\d)\s+rotation: (\d)\s+rotatable: (\d)\s+color: (\d+)(?:\s+pair: (\d))?(?:\s+iced: (\d))?',t):
        ty,x,y,d,r,ra,c=map(int,m.groups()[:7]); pr=int(m.group(8) or 0); ic=int(m.group(9) or 0)
        lv[(x,y)]=[('S',d,c),('M',r,bool(ra)),('B',),('I',c) if ic else ('F',c),('P',pr),('R',d)][ty]
    return lv
def hit_settings(lv,cell,limit=200):
    """Mirror settings (touched mirrors only) that send some beam into cell."""
    pt=partners(lv); src=[(c,p) for c,p in lv.items() if p[0]=='S']; out=[]
    def walk(x,y,d,asg,seen,rest):
        if len(out)>=limit: return
        while True:
            x+=d[0]; y+=d[1]
            if not INB(x,y): return nxt(rest,asg)
            if (x,y)==cell: out.append(dict(asg)); return
            q=lv.get((x,y))
            if q is None: continue
            if q[0]=='M':
                if (x,y,d) in seen: return nxt(rest,asg)
                opts=[asg[(x,y)]] if (x,y) in asg else ([0,1,2,3] if q[2] else [q[1]])
                for s in opts:
                    a=dict(asg); a[(x,y)]=s; nd=reflect(s,d)
                    if nd is None: nxt(rest,a)
                    else: walk(x,y,nd,a,seen|{(x,y,d)},rest)
                return
            if q[0]=='P':
                if (x,y) not in pt or (x,y,d) in seen: return nxt(rest,asg)
                seen=seen|{(x,y,d)}; x,y=pt[(x,y)]; continue
            return nxt(rest,asg)
    def nxt(rest,asg):
        if not rest: return
        (x,y),p=rest[0]; walk(x,y,DIRS[p[1]],asg,frozenset(),rest[1:])
    for k in range(len(src)): nxt(src[k:]+src[:k],{})
    return out
def tapscript(lv,sol,wait=2.6):
    """Taps for the whole level: light each rocket in turn (fewest taps), wait for it, then set the final solution."""
    cur=start_state(lv); L=dict(lv); parts=[]
    def taps_to(goal):
        s=[]
        for c in sorted(goal):
            for _ in range((goal[c]-cur[c])%4): s.append(f't {c[0]} {c[1]}')
            cur[c]=goal[c]
        return s
    for c in launch_all(lv) or []:
        opts=hit_settings(L,c)
        best=min(opts,key=lambda a:sum((v-cur[k])%4 for k,v in a.items()))
        parts+=taps_to(best); parts.append(f'w {wait}')
        t_=target(L,c); del L[c]
        if t_: L[t_]=('F',L[t_][1])
    parts+=taps_to(sol)
    return '; '.join(parts)
