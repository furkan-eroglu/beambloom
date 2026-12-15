"""Portal-aware level tools (8x14 board).
Pieces: ('S',dir,color) ('M',init,rotatable) ('B',) ('F',need) ('P',pair).
A beam entering a portal from any side leaves its partner's center in the same direction."""
import random, itertools, pickle, sys, os
W,H=8,14
DIRS=[(0,1),(1,0),(0,-1),(-1,0)]
COL={'P':1,'C':2,'Y':4,'W':8,'G':16,'R':32}
def reflect(state,d):
    dx,dy=d
    if state==0: return d if dy==0 else None
    if state==2: return d if dx==0 else None
    if state==1: return (dy,dx)
    return (-dy,-dx)
def state_for_turn(din,dout):
    for s in (1,3):
        if reflect(s,din)==dout: return s
INB=lambda x,y:0<=x<W and 0<=y<H
INSIDE=lambda c:1<=c[0]<=6 and 1<=c[1]<=12
def partners(lv):
    by={}
    for c,p in lv.items():
        if p[0]=='P': by.setdefault(p[1],[]).append(c)
    pt={}
    for cs in by.values():
        if len(cs)==2: pt[cs[0]]=cs[1]; pt[cs[1]]=cs[0]
    return pt
def taps(lv,sol): return sum((sol[c]-lv[c][1])%4 for c in sol)

# ---------------- exhaustive solver ----------------
def solve(lv,limit=50):
    pt=partners(lv)
    srcs=[(c,p) for c,p in lv.items() if p[0]=='S']
    flowers={c:p[1] for c,p in lv.items() if p[0]=='F'}
    needed=0
    for n in flowers.values(): needed|=n
    sols=[]
    def fail(i,col,assign,got):
        if col&needed: return
        trace(i+1,assign,got)
    def trace(i,assign,got):
        if len(sols)>=limit: return
        if i==len(srcs):
            if all(got.get(c,0)&n==n for c,n in flowers.items()): sols.append(dict(assign))
            return
        (sx,sy),(_,d,col)=srcs[i]
        walk(i,(sx,sy),DIRS[d],col,assign,got,frozenset())
    def walk(i,pos,d,col,assign,got,vis):
        x,y=pos
        while True:
            x+=d[0]; y+=d[1]
            if not INB(x,y): fail(i,col,assign,got); return
            p=lv.get((x,y))
            if p is None: continue
            if p[0]=='M':
                if ((x,y),d) in vis: fail(i,col,assign,got); return
                vis=vis|{((x,y),d)}
                if not p[2]: st=p[1]
                elif (x,y) in assign: st=assign[(x,y)]
                else:
                    for s in range(4):
                        assign[(x,y)]=s; nd=reflect(s,d)
                        if nd is None: fail(i,col,assign,got)
                        else: walk(i,(x,y),nd,col,assign,got,vis)
                        del assign[(x,y)]
                        if len(sols)>=limit: return
                    return
                nd=reflect(st,d)
                if nd is None: fail(i,col,assign,got); return
                d=nd; continue
            if p[0]=='P':
                if (x,y) not in pt or ((x,y),d) in vis: fail(i,col,assign,got); return
                vis=vis|{((x,y),d)}; x,y=pt[(x,y)]; continue
            if p[0]=='F':
                if col&needed and not (p[1]&col): return
                g=dict(got); g[(x,y)]=g.get((x,y),0)|col; trace(i+1,assign,g); return
            fail(i,col,assign,got); return
    trace(0,{},{})
    return sols

def search_size(lv):
    pt=partners(lv)
    src=[(c,p) for c,p in lv.items() if p[0]=='S']
    n=[0]
    def trace(i,x,y,d,asg,seen):
        n[0]+=1
        while True:
            x+=d[0]; y+=d[1]
            if not INB(x,y): return nxt(i+1,asg)
            q=lv.get((x,y))
            if q is None: continue
            if q[0]=='M':
                if (x,y,d) in seen: return nxt(i+1,asg)
                opts=[asg[(x,y)]] if (x,y) in asg else ([0,1,2,3] if q[2] else [q[1]])
                for s in opts:
                    a=dict(asg); a[(x,y)]=s; nd=reflect(s,d)
                    if nd is None: nxt(i+1,a)
                    else: trace(i,x,y,nd,a,seen|{(x,y,d)})
                return
            if q[0]=='P':
                if (x,y) not in pt or (x,y,d) in seen: return nxt(i+1,asg)
                seen=seen|{(x,y,d)}; x,y=pt[(x,y)]; continue
            return nxt(i+1,asg)
    def nxt(i,asg):
        if i==len(src): return
        (x,y),p=src[i]; trace(i,x,y,DIRS[p[1]],asg,frozenset())
    nxt(0,{})
    return n[0]

def reachable(lv):
    pt=partners(lv); seen=set(); cells=set()
    def walk(x,y,d,depth):
        if depth>40: return
        while True:
            x+=d[0]; y+=d[1]
            if not INB(x,y) or (x,y,d) in seen: return
            seen.add((x,y,d)); cells.add((x,y))
            q=lv.get((x,y))
            if q is None: continue
            if q[0]=='M':
                for s in range(4):
                    nd=reflect(s,d)
                    if nd: walk(x,y,nd,depth+1)
                return
            if q[0]=='P' and (x,y) in pt: x,y=pt[(x,y)]; continue
            return
    for c,p in lv.items():
        if p[0]=='S': walk(c[0],c[1],DIRS[p[1]],0)
    return cells

# ---------------- one beam with fixed mirror states ----------------
def beam(lv,st,src,pt=None):
    pt=partners(lv) if pt is None else pt
    p=lv[src]; x,y=src; dd=DIRS[p[1]]; vis=set()
    cells=[]; visited=[]; turned=False; fpt=None; portals=[]; end=None
    while True:
        x+=dd[0]; y+=dd[1]
        if not INB(x,y): end=('E',(x,y)); break
        q=lv.get((x,y)); visited.append((x,y))
        o='h' if dd[1]==0 else 'v'
        if q is None: cells.append((x,y,o)); continue
        if q[0]=='M':
            if (x,y,dd) in vis: end=('L',(x,y)); break
            vis.add((x,y,dd)); nd=reflect(st.get((x,y),q[1]),dd)
            if nd is None: end=('M',(x,y)); break
            if nd==dd: cells.append((x,y,o))
            elif q[2]: turned=True
            dd=nd; continue
        if q[0]=='P':
            if (x,y) not in pt or (x,y,dd) in vis: end=('P',(x,y)); break
            vis.add((x,y,dd)); portals.append((x,y))
            if fpt is None: fpt=turned
            x,y=pt[(x,y)]; visited.append((x,y)); continue
        end=(q[0],(x,y)); break
    return dict(cells=cells,visited=visited,portals=portals,turned_before_portal=fpt,end=end)
def beams(lv,st):
    pt=partners(lv)
    return {c:beam(lv,st,c,pt) for c,p in lv.items() if p[0]=='S'}
def simulate(lv,st):
    got={}
    for c,b in beams(lv,st).items():
        if b['end'][0]=='F': got[b['end'][1]]=got.get(b['end'][1],0)|lv[c][2]
    return all((got.get(c,0)&p[1])==p[1] for c,p in lv.items() if p[0]=='F')
def start_state(lv): return {c:p[1] for c,p in lv.items() if p[0]=='M'}
def title_hits(lv,st):
    return [b['end'][1][0] for b in beams(lv,st).values() if b['end'][0]=='E' and b['end'][1][1]>=H and b['end'][1][0]<=5]
def overlaps(lv,st):
    bs=list(beams(lv,st).values()); over=set()
    for i in range(len(bs)):
        for j in range(i+1,len(bs)): over|=set(bs[i]['cells'])&set(bs[j]['cells'])
    return sorted(over)

# ---------------- naive player ----------------
def routes(lv,pt,src,fx,maxturn=5):
    (sx,sy),(_,d,col)=src; out=[]
    def walk(x,y,dd,asg,cost,vis):
        while True:
            x+=dd[0]; y+=dd[1]
            if not INB(x,y): return
            p=lv.get((x,y))
            if p is None: continue
            if p[0]=='M':
                if (x,y,dd) in vis: return
                v=vis|{(x,y,dd)}
                opts=[fx[(x,y)]] if (x,y) in fx else ([asg[(x,y)]] if (x,y) in asg else (range(4) if p[2] else [p[1]]))
                for s in opts:
                    nd=reflect(s,dd)
                    if nd is None: continue
                    c2=cost+(nd!=dd and (x,y) not in fx)
                    if c2>maxturn: continue
                    a=dict(asg); a[(x,y)]=s; walk(x,y,nd,a,c2,v)
                return
            if p[0]=='P':
                if (x,y) not in pt or (x,y,dd) in vis: return
                vis=vis|{(x,y,dd)}; x,y=pt[(x,y)]; continue
            if p[0]=='F':
                if p[1]&col: out.append((cost,asg))
                return
            return
    walk(sx,sy,DIRS[d],{},0,frozenset())
    if not out: return []
    m=min(o[0] for o in out); res=[]; seen=set()
    for c,a in out:
        if c==m:
            k=tuple(sorted(a.items()))
            if k not in seen: seen.add(k); res.append(a)
    return res
def rate(lv,maxorders=120,seed=0):
    pt=partners(lv)
    srcs=[(c,p) for c,p in lv.items() if p[0]=='S']
    orders=list(itertools.permutations(range(len(srcs))))
    if len(orders)>maxorders: random.Random(seed).shuffle(orders); orders=orders[:maxorders]
    def go(order,i,fx,w):
        if i==len(order): return w*simulate(lv,fx)
        rs=routes(lv,pt,srcs[order[i]],fx)
        if not rs: return 0.0
        rs=rs[:8]
        return sum(go(order,i+1,{**fx,**a},w/len(rs)) for a in rs)
    return sum(go(o,0,{},1.0) for o in orders)/len(orders)

# ---------------- portal necessity / tinkerer ----------------
def without_pair(lv,k=None):
    return {c:p for c,p in lv.items() if not (p[0]=='P' and (k is None or p[1]==k))}
def portals_needed(lv):
    """Every portal pair is essential: with that pair removed the level has no solution."""
    ks=sorted({p[1] for p in lv.values() if p[0]=='P'})
    return all(not solve(without_pair(lv,k),1) for k in ks)
def tinker(lv,runs=300,attempts=30,seed=1):
    """Share of random tinkerers that solve the level: each attempt turns a mirror the light touches to
    another angle and keeps it unless fewer needed colors arrive at flowers."""
    rng=random.Random(seed); pt=partners(lv)
    rot=[c for c,p in lv.items() if p[0]=='M' and p[2]]
    need={c:p[1] for c,p in lv.items() if p[0]=='F'}; full=sum(bin(n).count('1') for n in need.values())
    cache={}
    def ev(st):
        k=tuple(st[c] for c in rot)
        if k in cache: return cache[k]
        got={}; vis=set()
        for c,p in lv.items():
            if p[0]!='S': continue
            b=beam(lv,st,c,pt); vis|=set(b['visited'])
            if b['end'][0]=='F': got[b['end'][1]]=got.get(b['end'][1],0)|p[2]
        s=sum(bin(got.get(f,0)&n).count('1') for f,n in need.items())
        cache[k]=(s,[c for c in rot if c in vis]); return cache[k]
    st0=start_state(lv); wins=0
    for _ in range(runs):
        st=dict(st0); s,vis=ev(st)
        for _a in range(attempts):
            if s==full: break
            if not vis: break
            c=rng.choice(vis); ns=dict(st); ns[c]=rng.choice([v for v in range(4) if v!=st[c]])
            s2,v2=ev(ns)
            if s2>=s: st,s,vis=ns,s2,v2
        wins+=(s==full)
    return wins/runs

def naive_ends(lv,maxorders=60,seed=0):
    """Mirror settings the naive player ends with (every order and tie)."""
    pt=partners(lv); srcs=[(c,p) for c,p in lv.items() if p[0]=='S']
    orders=list(itertools.permutations(range(len(srcs))))
    if len(orders)>maxorders: random.Random(seed).shuffle(orders); orders=orders[:maxorders]
    ends=[]
    def go(order,i,fx):
        if len(ends)>400: return
        if i==len(order): ends.append(fx); return
        rs=routes(lv,pt,srcs[order[i]],fx)
        if not rs: ends.append(fx); return
        for a in rs[:6]: go(order,i+1,{**fx,**a})
    for o in orders: go(o,0,{})
    return ends
def naive_profile(lv,sol,maxorders=60,seed=0):
    """Weighted like rate(): returns (share solved, share within 2 wrong mirrors of the solution)."""
    pt=partners(lv); st0=start_state(lv); srcs=[(c,p) for c,p in lv.items() if p[0]=='S']
    orders=list(itertools.permutations(range(len(srcs))))
    if len(orders)>maxorders: random.Random(seed).shuffle(orders); orders=orders[:maxorders]
    acc=[0.0,0.0]
    def dist(fx): return sum(1 for c,v in sol.items() if fx.get(c,st0[c])!=v)
    def go(order,i,fx,w):
        if i==len(order) or not (rs:=routes(lv,pt,srcs[order[i]],fx)):
            d=0 if simulate(lv,{**st0,**fx}) else max(1,dist(fx))
            acc[0]+=w*(d==0); acc[1]+=w*(d<=2); return
        rs=rs[:8]
        for a in rs: go(order,i+1,{**fx,**a},w/len(rs))
    for o in orders: go(o,0,{},1.0)
    return acc[0]/len(orders),acc[1]/len(orders)
def naive_distance(lv,sol):
    """Fewest solution mirrors the naive player still has wrong (unset mirrors count as their start angle)."""
    st0=start_state(lv); best=99
    for fx in naive_ends(lv):
        d=sum(1 for c,v in sol.items() if fx.get(c,st0[c])!=v)
        best=min(best,d)
    return best

# ---------------- checklist ----------------
def adj4(a,b): return abs(a[0]-b[0])+abs(a[1]-b[1])==1
def cheb(a,b): return max(abs(a[0]-b[0]),abs(a[1]-b[1]))
def checklist(lv,sol=None):
    sols=solve(lv,3)
    sol=sols[0] if sols else {}
    st0=start_state(lv); full={**st0,**sol}
    src=[c for c,p in lv.items() if p[0]=='S']; fl=[c for c,p in lv.items() if p[0]=='F']
    por=[c for c,p in lv.items() if p[0]=='P']
    b0=beams(lv,st0); bs=beams(lv,full)
    r=dict(
        unique=[] if len(sols)==1 else [len(sols)],
        solvedAtStart=['yes'] if simulate(lv,st0) else [],
        edge=[c for c in lv if c[0] in (0,W-1) or c[1] in (0,H-1)],
        adjS=[(a,b) for a in src for b in src if a<b and cheb(a,b)==1],
        nearF=[(c,f) for c in lv for f in fl if c!=f and cheb(c,f)<=1],
        adjM=[(a,b) for a in lv for b in lv if a<b and lv[a][0]=='M' and lv[b][0]=='M' and adj4(a,b)],
        adjP=[(a,b) for a in por for b in lv if a!=b and lv[b][0] in 'MSP' and adj4(a,b)],
        badtap=[c for c in sol if (sol[c]-lv[c][1])%4 not in (1,2)],
        startPortal=[c for c,b in b0.items() if b['portals']],
        directPortal=[c for c,b in bs.items() if b['portals'] and not b['turned_before_portal']],
        unusedPortal=[c for c in por if not any(c in b['portals'] or c in b['visited'] for b in bs.values())],
        overlap=overlaps(lv,full),
        title=title_hits(lv,st0),
        uselessStone=[c for c,p in lv.items() if p[0]=='B' and len(solve({k:v for k,v in lv.items() if k!=c},2))==1
                      and portals_needed({k:v for k,v in lv.items() if k!=c})],
        portalNotNeeded=[] if portals_needed(lv) else ['yes'],
        idleBeam=[c for c,b in bs.items() if not any(lv.get(v,('x',))[0]=='M' and lv[v][2] for v in b['visited'])],
    )
    return {k:v for k,v in r.items() if v}, sol

# ---------------- generator ----------------
SOL={}; PT={}
def blocks(lv,c,kinds='MSP'):
    return any((c[0]+a,c[1]+b) in lv and lv[(c[0]+a,c[1]+b)][0] in kinds for a,b in DIRS)
def randpath(rng,lv,pathcells,forbid,s,d,target,turns,ptodo,pprob):
    for _ in range(80):
        pos=s; dd=DIRS[d]; out=[]; used={s}; t=0; turned=False; newp=[]; ok=False
        for _step in range(16):
            run=[]; x,y=pos
            while True:
                x+=dd[0]; y+=dd[1]
                if not INB(x,y): break
                if (x,y)==target: run.append(((x,y),'T')); break
                q=lv.get((x,y))
                if q and q[0]=='P' and (x,y) in PT: run.append(((x,y),'J')); break
                if (x,y) in SOL and (x,y) not in used:
                    nd=reflect(SOL[(x,y)],dd)
                    if nd is None or nd==dd: break
                    run.append(((x,y),'X')); break
                if q or (x,y) in used: break
                run.append(((x,y),None))
            last=run[-1][1] if run else None
            if last=='J':
                c=run[-1][0]
                if not turned: break
                out+=[(cc,None) for cc,_ in run[:-1]]; out.append((c,'J'))
                for cc,_ in run: used.add(cc)
                pos=PT[c]; used.add(pos); continue
            if last=='X':
                if t>=turns: break
                c=run[-1][0]; out+=[(cc,None) for cc,_ in run[:-1]]; out.append((c,'X'))
                for cc,_ in run: used.add(cc)
                pos=c; dd=reflect(SOL[c],dd); t+=1; turned=True; continue
            if last=='T' and t==turns:
                out+=[(c,None) for c,_ in run[:-1]]; ok=True; break
            cand=[i for i,(c,k) in enumerate(run) if k is None and i>=1 and c not in pathcells and c not in forbid and INSIDE(c) and not blocks(lv,c)]
            if not cand: break
            i=rng.choice(cand)
            placep = turned and len(ptodo)>len(newp)//2 and (t==turns or rng.random()<pprob)
            if placep:
                entry=run[i][0]
                exits=[(ex,ey) for ex in range(1,W-1) for ey in range(1,H-1)
                       if (ex,ey) not in lv and (ex,ey) not in pathcells and (ex,ey) not in used and (ex,ey) not in forbid
                       and (ex,ey)!=entry and cheb((ex,ey),entry)>=3 and not blocks(lv,(ex,ey)) and not adj4((ex,ey),entry)
                       and not (ex==entry[0] if dd[0]==0 else ey==entry[1])
                       and INB(ex+dd[0],ey+dd[1]) and (ex+dd[0],ey+dd[1]) not in lv]
                if not exits: break
                ex=rng.choice(exits); k=ptodo[len(newp)//2]
                lv[entry]=('P',k); lv[ex]=('P',k); PT[entry]=ex; PT[ex]=entry; newp+=[entry,ex]
                out+=[(c,None) for c,_ in run[:i]]; out.append((entry,'J')); out.append((ex,'J'))
                for cc,_ in run[:i+1]: used.add(cc)
                used.add(ex); pos=ex; continue
            if t>=turns: break
            out+=[(c,None) for c,_ in run[:i]]; c=run[i][0]
            nd=rng.choice([(dd[1],dd[0]),(-dd[1],-dd[0])]); out.append((c,state_for_turn(dd,nd)))
            for cc,_ in run[:i+1]: used.add(cc)
            pos=c; dd=nd; t+=1; turned=True
        if ok: return out,[lv[c][1] for c in newp[::2]]
        for c in newp: del lv[c]; PT.pop(c,None)
    return None

def gen(rng,groups,turns,decoy,npass,npairs,pprob,portal_beams):
    global SOL,PT
    lv={}; pathcells={}; sol={}; fl=[]; SOL=sol; PT={}
    for need in groups:
        for _ in range(200):
            c=(rng.randint(1,6),rng.randint(2,11))
            if c not in lv and all(cheb(c,f)>=3 for f in fl): break
        else: return None
        lv[c]=('F',sum(COL[x] for x in need)); fl.append(c)
    forbid={(f[0]+a,f[1]+b) for f in fl for a in (-1,0,1) for b in (-1,0,1)}
    ptodo=list(npairs) if isinstance(npairs,(list,tuple)) else list(range(npairs)); beam_i=0
    for k,need in enumerate(groups):
        for col in need:
            ok=False
            want=ptodo if beam_i in portal_beams else []
            for _ in range(400):
                s=(rng.randint(1,6),rng.randint(1,12))
                if s in lv or s in pathcells or s in forbid or blocks(lv,s,'P'): continue
                if any(p[0]=='S' and cheb(s,c)<=1 for c,p in lv.items()): continue
                d=rng.randrange(4)
                r=randpath(rng,lv,pathcells,forbid,s,d,fl[k],rng.randint(*turns),want,pprob)
                if r: ok=True; break
            if not ok: return None
            path,placed=r
            for p_ in placed: ptodo.remove(p_)
            lv[s]=('S',d,COL[col]); beam_i+=1
            for c,kind in path:
                pathcells.setdefault(c,set()).add(col)
                if kind in ('X','J'): continue
                if kind is not None: lv[c]=('M',None,True); sol[c]=kind
    if ptodo: return None
    def free_spot(c): return INSIDE(c) and c not in lv and c not in forbid and not blocks(lv,c,'MP')
    straight=[c for c,s in pathcells.items() if len(s)==1 and free_spot(c)]; rng.shuffle(straight)
    for c in straight[:npass]:
        horiz=((c[0]-1,c[1]) in pathcells or (c[0]+1,c[1]) in pathcells) and not ((c[0],c[1]-1) in pathcells and (c[0],c[1]+1) in pathcells)
        lv[c]=('M',None,True); sol[c]=0 if horiz else 2
    near=[c for c in reachable({**lv,**{cc:('M',0,True) for cc in sol}}) if c not in pathcells and free_spot(c)]
    rng.shuffle(near); dec=[]
    for c in near:
        if len(dec)>=decoy: break
        if free_spot(c): lv[c]=('M',None,True); dec.append(c)
    for c,p in list(lv.items()):
        if p[0]=='M': lv[c]=('M',0,True)
    return lv,dict(sol),pathcells

def roll_start(rng,lv,sol,tries=60):
    """Initial mirror states: solution mirrors 1-2 taps away, decoys random; start must not be solved,
    no beam may enter a portal and no beam may cross the title area."""
    for _ in range(tries):
        l2=dict(lv)
        for c,p in lv.items():
            if p[0]=='M': l2[c]=('M',(sol[c]-rng.choice([1,2]))%4 if c in sol else rng.randrange(4),True)
        st=start_state(l2)
        if simulate(l2,st) or title_hits(l2,st): continue
        if any(b['portals'] for b in beams(l2,st).values()): continue
        return l2
    return None

def okspot(lv,c,path):
    return c not in path and c not in lv and INSIDE(c) and not any(cheb(c,f)<=1 for f,q in lv.items() if q[0]=='F') and not blocks(lv,c,'MSPB')
def run(name,spec,tries,seed):
    groups=spec['groups']; rng=random.Random(seed); best=None
    lo,hi,aim=spec['rate']; pairs=spec['pairs']; npair=len(pairs) if isinstance(pairs,(list,tuple)) else pairs
    for i in range(tries):
        g=gen(rng,groups,spec.get('turns',(1,3)),spec.get('decoy',0),spec.get('npass',0),pairs,spec.get('pprob',0.5),spec.get('portal_beams',range(99)))
        if not g: continue
        lv,want,path=g
        if sum(1 for c,p in lv.items() if p[0]=='M' and c not in want)!=spec.get('decoy',0): continue
        sols=solve(lv,8)
        # stones: close other solutions, then routes that skip a portal
        for _ in range(spec.get('stone',0)):
            alts=[s for s in sols if s!=want]
            if not alts: break
            cells=set()
            for a in alts:
                for b in beams(lv,{**start_state(lv),**a}).values(): cells|=set(b['visited'])
            cand=[c for c in cells if okspot(lv,c,path)]; rng.shuffle(cand)
            for c in cand:
                l2=dict(lv); l2[c]=('B',); s2=solve(l2,8)
                if s2 and want in s2 and len(s2)<len(sols): lv=l2; sols=s2; break
            else: break
        if len(sols)!=1 or set(sols[0])!=set(want): continue
        sol=sols[0]
        if npair and not portals_needed(lv):
            if not spec.get('needstone'): continue
            done=False
            for k in sorted({p[1] for p in lv.values() if p[0]=='P'}):
                lk=without_pair(lv,k); ak=solve(lk,6)
                if not ak: continue
                cells=set()
                for a in ak:
                    for b in beams(lk,{**start_state(lk),**a}).values(): cells|=set(b['visited'])
                cand=[c for c in cells if okspot(lv,c,path)]; rng.shuffle(cand)
                for c in cand:
                    l2=dict(lv); l2[c]=('B',)
                    s2=solve(l2,3)
                    if len(s2)==1 and s2[0]==sol and portals_needed(l2): lv=l2; done=True; break
                break
            if not done: continue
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
        if len(lv)>spec.get('maxpieces',99): continue
        lv2=roll_start(rng,lv,sol)
        if not lv2: continue
        lv=lv2
        if taps(lv,sol)>spec.get('maxtaps',12): continue
        bad_,_=checklist(lv)
        if bad_: continue
        r,near=naive_profile(lv,sol,spec.get('orders',60))
        if not lo<=r<=hi or near>spec.get('near',1.0): continue
        tk=near
        xs=[c[0] for c in lv]; ys=[c[1] for c in lv]
        spread=(max(xs)-min(xs))*1.5+(max(ys)-min(ys))
        shared=sum(1 for c in sol if sum(1 for b in bs.values() if c in b['visited'])>=2)
        nb=sum(1 for q in lv.values() if q[0]=='B')
        score=-abs(r-aim)*30-tk*spec.get('tinkw',10)+shared*3+spread*0.2-len(lv)*0.6+4*nb
        if best is None or score>best[0]:
            best=(score,lv,sol,taps(lv,sol),nm,n,r)
            pickle.dump(best,open(f'{name}.pkl','wb'))
            print(name,i,'rate',round(r,3),'near',round(near,2),'shared',shared,'uses',puses,'taps',best[3],'mirrors',nm,'stones',nb,'pieces',len(lv),flush=True)
    return best

# ---------------- assets ----------------
HDR='''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 6675473300747ed4a91ff8d3d8e69599, type: 3}
  m_Name: NAME
  m_EditorClassIdentifier: Beambloom.Runtime::Beambloom.LevelData
  width: 8
  height: 14
  pieces:'''
def write(path,lv):
    name=os.path.splitext(os.path.basename(path))[0]
    out=[HDR.replace('NAME',name)]
    order={'S':0,'M':1,'B':2,'F':3,'P':4}
    for (x,y),p in sorted(lv.items(),key=lambda kv:(order[kv[1][0]],kv[1][1] if kv[1][0]=='P' else 0,kv[0])):
        typ=order[p[0]]
        out.append(f'''  - type: {typ}
    cell: {{x: {x}, y: {y}}}
    direction: {p[1] if p[0]=='S' else 0}
    rotation: {p[1] if p[0]=='M' else 0}
    rotatable: {(1 if p[2] else 0) if p[0]=='M' else 0}
    color: {p[2] if p[0]=='S' else (p[1] if p[0]=='F' else 0)}
    pair: {p[1] if p[0]=='P' else 0}''')
    open(path,'w',newline='\n').write('\n'.join(out)+'\n')
def load(path):
    import re
    t=open(path).read(); lv={}
    for m in re.finditer(r'- type: (\d)\s+cell: \{x: (\d+), y: (\d+)\}\s+direction: (\d)\s+rotation: (\d)\s+rotatable: (\d)\s+color: (\d+)(?:\s+pair: (\d))?',t):
        ty,x,y,d,r,ra,c=map(int,m.groups()[:7]); pr=int(m.group(8) or 0)
        lv[(x,y)]=[('S',d,c),('M',r,bool(ra)),('B',),('F',c),('P',pr)][ty]
    return lv
def tapscript(lv,sol):
    return '; '.join(f't {c[0]} {c[1]}' for c in sorted(sol) for _ in range((sol[c]-lv[c][1])%4))
