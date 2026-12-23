# anim_doctor.py -- rig-agnostic animation diagnostics for Blender. Run through MCP:
#   g={}; exec(open(".../scripts/anim_doctor.py").read(), g); F=g['diagnose']("ActionName")      # one action
#   g['diagnose_all']()                                                                          # every action, one line each
# Works on any humanoid armature whose bones can be mapped by name (UE, Mixamo, Rigify DEF-, MakeHuman/MPFB style).
# Everything is measured in world space from evaluated pose bones and evaluated meshes; nothing in the file is changed.
import bpy, math, re
from mathutils import Vector, Quaternion
from mathutils.bvhtree import BVHTree

LIM=dict(elbow_min=3, knee_min=2, hinge_step=45, hinge_jerk=35, bend_rel=110, w_pelvis=20, w_chest=35, w_limb=60, w_hand=80, pop=14,
         floor=-0.012, slide=0.005, zmp=-0.08, com_ah=7.0, com_az=-10.5, pen_depth=0.015, pen_count=3, poke_tol=0.006, stretch=0.975, stretch_run=8, seam_deg=3.0)
HINT={
 'scale':("scale keys on bones","delete scale f-curves; engines mis-handle bone scale"),
 'flip':("quaternion sign flips between keys","make consecutive keys compatible (q.make_compatible(prev)) and re-key"),
 'hyper':("joint passes through straight (IK target beyond reach or pole flip)","pull the IK target inside reach or lower the pelvis; keep a minimum bend"),
 'hinge_step':("joint angle jumps between frames: two solver solutions or a pole flip","re-key the island of frames from its neighbours, then smooth"),
 'bend':("wrist/ankle bent far from rest: target orientation asks more than the joint has","rotate the grip/foot target or move the limb root (turn the body), do not force the joint"),
 'speed':("faster than a body can move that segment","spread the motion over more frames or reduce the arc"),
 'pop':("single-frame acceleration spike","check keys around the frame: stray key, flipped quaternion, constraint switching"),
 'floor':("foot below its rest ground height","raise the IK target / pelvis; check the heel-toe pivot"),
 'slide':("planted foot moves on the ground","finish horizontal travel before contact; pin the IK target while planted"),
 'zmp':("balance: zero-moment point outside the feet (weightless or teleporting body)","slow the weight shift, shorten the step, move the pelvis over the stance foot before lifting the other"),
 'com':("centre of mass accelerates harder than legs or gravity allow","retime the body translation (S-curve over more frames)"),
 'pen':("limb inside the body","move the hand/foot target outward or swivel the elbow/knee; if it is already there in the idle, fix the idle first"),
 'poke':("one skinned layer shows through another","pose-aware mask of the inner layer, tuck it under the outer one, or fix weights near that joint"),
 'stretch':("limb held fully straight for many frames (target at the edge of reach)","bring the target closer; reach should stay under ~0.92 of limb length"),
 'seam':("first and last pose differ","blend the ends to the shared idle pose, or mark the clip as non-looping"),
 'drift':("body travels but the root bone does not","either return to the start (in-place) or bake the travel onto the root"),
 'grip':("second hand slides on the prop","drive both hands from one prop controller and bake; do not key them separately"),
}
SKIP=('twist','ik','pole','roll','ctrl','mch','target','helper','holster','weapon','prop','socket')
ROLES=[('pelvis',('pelvis','hips','hip')),('spine',('spine','chest','torso','abdomen')),('neck',('neck',)),('head',('head',)),('clavicle',('clavicle','shoulder','collar')),
       ('upperarm',('upperarm','upper_arm','uparm','arm')),('forearm',('lowerarm','forearm','lower_arm','fore_arm')),('hand',('hand',)),
       ('thigh',('thigh','upleg','upperleg','upper_leg')),('shin',('calf','shin','lowerleg','lower_leg','leg')),('foot',('foot',)),('toe',('ball','toe','toebase','toes'))]
def _norm(n):
    s=n.lower()
    for p in ('def-','org-','mixamorig:','mixamorig','bip01 ','bip001 '): 
        if s.startswith(p): s=s[len(p):]
    side=''
    m=re.search(r'[._\- ](l|left)$',s) or re.search(r'^(l|left)[._\- ]',s)
    if m or s.startswith('left'): side='l'
    m2=re.search(r'[._\- ](r|right)$',s) or re.search(r'^(r|right)[._\- ]',s)
    if m2 or s.startswith('right'): side='r'
    s=re.sub(r'[._\- ](l|left|r|right)$','',s); s=re.sub(r'^(left|right)','',s); s=re.sub(r'^(l|r)[._\- ]','',s)
    core=re.sub(r'[._\- ]','_',s).strip('_'); core=re.sub(r'_?0*\d+$','',core)
    return core,side
def find_rig():
    o=bpy.context.active_object
    if o and o.type=='ARMATURE': return o
    arms=[o for o in bpy.data.objects if o.type=='ARMATURE']
    return max(arms,key=lambda a:sum(1 for c in bpy.data.objects if c.type=='MESH' and any(m.type=='ARMATURE' and m.object==a for m in c.modifiers))) if arms else None
def bone_map(rig):
    """role -> bone name; sided roles as 'hand_l'. Shallowest matching deform bone wins; spine is a list from pelvis upward."""
    B=rig.data.bones; depth=lambda b: len(b.parent_recursive); M={}; spine=[]
    for b in sorted(B,key=depth):
        low=b.name.lower()
        if any(k in low for k in SKIP): continue
        core,side=_norm(b.name)
        for role,names in ROLES:
            if core in names:
                if role in ('upperarm','forearm','hand','thigh','shin','foot','toe','clavicle'):
                    if side and role+'_'+side not in M: M[role+'_'+side]=b.name
                elif role=='spine': spine.append(b.name)
                elif role not in M: M[role]=b.name
                break
    if 'pelvis' not in M and spine: M['pelvis']=spine.pop(0)
    M['spine']=spine
    roots=[b for b in B if b.parent is None]
    if 'pelvis' in M:
        top=B[M['pelvis']]
        while top.parent: top=top.parent
        if top.name!=M['pelvis']: M['root']=top.name
    return M
def _region_of(rig,M):
    B=rig.data.bones; tag={}
    for s in 'lr':
        for r_ in ('upperarm','forearm','hand'):
            if r_+'_'+s in M: tag[M[r_+'_'+s]]='arm'+s.upper()
        for r_ in ('thigh','shin','foot','toe'):
            if r_+'_'+s in M: tag[M[r_+'_'+s]]='leg'+s.upper()
    def reg(name):
        b=B.get(name)
        while b:
            if b.name in tag: return tag[b.name]
            b=b.parent
        return 'torso'
    return reg
def _evco(o):
    mods=[m for m in o.modifiers if m.type in ('MASK','SOLIDIFY','SUBSURF','MULTIRES','DECIMATE')]; st=[m.show_viewport for m in mods]
    for m in mods: m.show_viewport=False
    dg=bpy.context.evaluated_depsgraph_get(); dg.update(); e=o.evaluated_get(dg); me=e.to_mesh(); c=[o.matrix_world@v.co for v in me.vertices]; e.to_mesh_clear()
    for m,s in zip(mods,st): m.show_viewport=s
    return c
def _hidden(o):
    h=set()
    for m in o.modifiers:
        if m.type=='MASK' and m.show_viewport and m.vertex_group in o.vertex_groups:
            gi=o.vertex_groups[m.vertex_group].index; ing={v.index for v in o.data.vertices if any(g.group==gi and g.weight>0.5 for g in v.groups)}
            h|= ing if m.invert_vertex_group else (set(range(len(o.data.vertices)))-ing)
    return h
def _absent(o,hidden):
    n=len(o.data.vertices); par=list(range(n))
    def find(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in o.data.edges:
        a,b=find(e.vertices[0]),find(e.vertices[1])
        if a!=b: par[a]=b
    vis={find(i) for i in range(n) if i not in hidden}
    return {i for i in hidden if find(i) not in vis}
def _hull(pts):
    pts=sorted(set((round(p[0],4),round(p[1],4)) for p in pts))
    if len(pts)<3: return pts
    cr=lambda o,a,b:(a[0]-o[0])*(b[1]-o[1])-(a[1]-o[1])*(b[0]-o[0]); lo=[]; up=[]
    for p in pts:
        while len(lo)>=2 and cr(lo[-2],lo[-1],p)<=0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up)>=2 and cr(up[-2],up[-1],p)<=0: up.pop()
        up.append(p)
    return lo[:-1]+up[:-1]
def _segd(p,a,b):
    dx,dy=b[0]-a[0],b[1]-a[1]; L=dx*dx+dy*dy; t=0 if L==0 else max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/L)); return math.hypot(p[0]-(a[0]+t*dx),p[1]-(a[1]+t*dy))
def _margin(p,h):
    if not h: return -9.0
    if len(h)==1: return -math.hypot(p[0]-h[0][0],p[1]-h[0][1])
    if len(h)==2: return -_segd(p,h[0],h[1])
    ins=True; d=9.0
    for i in range(len(h)):
        a=h[i]; b=h[(i+1)%len(h)]
        if (b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])<0: ins=False
        d=min(d,_segd(p,a,b))
    return d if ins else -d
def _sang(a,b):
    x=math.degrees(a.rotation_difference(b).angle); return min(x,360-x)

def diagnose(action=None, rig=None, mesh_step=None, verbose=True):
    sc=bpy.context.scene; rig=rig or find_rig(); ad=rig.animation_data; B=rig.data.bones; P=rig.pose.bones; MW=rig.matrix_world
    act=bpy.data.actions[action] if isinstance(action,str) else (action or ad.action)
    old=(ad.action, getattr(ad,'action_slot',None), sc.frame_current)
    ad.action=act
    if hasattr(act,'slots') and len(act.slots): ad.action_slot=act.slots[0]
    f0,f1=int(act.frame_range[0]),int(act.frame_range[1]); FR=list(range(f0,f1+1)); n=len(FR)
    M=bone_map(rig); fps=sc.render.fps/sc.render.fps_base; F=[]
    def add(code,sev,title,val,lim,frame='',where=''): F.append(dict(code=code,sev=sev,title=title,value=val,limit=lim,frame=frame,where=where,cause=HINT[code][0],fix=HINT[code][1]))
    height=max((MW@b.tail_local).z for b in B)-min((MW@b.head_local).z for b in B); k=height/1.75 if height>0.3 else 1.0
    # ---- f-curve hygiene
    fcs=[]
    try:
        for L in act.layers:
            for s_ in L.strips:
                for cb in s_.channelbags: fcs+=list(cb.fcurves)
    except Exception: fcs=list(getattr(act,'fcurves',[]))
    sk=sum(1 for fc in fcs if fc.data_path.endswith('scale') and any(abs(kp.co.y-1)>1e-4 for kp in fc.keyframe_points))
    if sk: add('scale',2,'animated bone scale',sk,0)
    grp={}; flips=0
    for fc in fcs:
        if fc.data_path.endswith('rotation_quaternion'): grp.setdefault(fc.data_path,{})[fc.array_index]=fc
    for dp,g in grp.items():
        if len(g)==4:
            pv=None
            for f in FR:
                q=Quaternion([g[i].evaluate(f) for i in range(4)])
                if pv is not None and q.dot(pv)<0: flips+=1
                pv=q
    if flips: add('flip',2,'quaternion sign flips',flips,0)
    # ---- sample
    track=[M[r_] for r_ in M if r_ not in ('spine','root') ]+M['spine']
    D=dict(pos={},q={},com=[],sup=[],root=[])
    restz={}
    for s in 'lr':
        for r_ in ('foot','toe'):
            if r_+'_'+s in M: b=B[M[r_+'_'+s]]; restz[r_+'_'+s]=((MW@b.head_local).z,(MW@b.tail_local).z)
    SEG=[]
    if 'pelvis' in M and M['spine']: SEG.append((M['pelvis'],'head',M['spine'][-1],'tail',0.497,0.5))
    if 'head' in M: SEG.append((M['head'],'head',M['head'],'tail',0.081,0.5))
    for s in 'lr':
        for a,b,m_,r_ in (('upperarm','forearm',0.028,0.436),('forearm','hand',0.016,0.43),('thigh','shin',0.10,0.433),('shin','foot',0.0465,0.433)):
            if a+'_'+s in M and b+'_'+s in M: SEG.append((M[a+'_'+s],'head',M[b+'_'+s],'head',m_,r_))
        if 'hand_'+s in M: SEG.append((M['hand_'+s],'head',M['hand_'+s],'tail',0.006,0.5))
        if 'foot_'+s in M: SEG.append((M['foot_'+s],'head',M['foot_'+s],'tail',0.0145,0.5))
    props=[o for o in bpy.data.objects if o.parent==rig and o.parent_type=='BONE' and o.type=='MESH']     # weapons, shields: about 2 % of body mass each
    for f in FR:
        sc.frame_set(f)
        for nme in track:
            pb=P[nme]; D['pos'].setdefault(nme,[]).append(((MW@pb.head).copy(),(MW@pb.tail).copy())); D['q'].setdefault(nme,[]).append((MW@pb.matrix).to_quaternion())
        pt=lambda b,e: MW@(P[b].head if e=='head' else P[b].tail)
        com=Vector(); mt=0
        for a,ae,b,be,m_,r_ in SEG: p0=pt(a,ae); p1=pt(b,be); com+=m_*(p0+(p1-p0)*r_); mt+=m_
        for o in props: com+=0.02*(o.matrix_world@(sum((Vector(c) for c in o.bound_box),Vector())/8)); mt+=0.02
        D['com'].append(com/mt if mt else Vector())
        sup=[]
        for s in 'lr':
            if 'foot_'+s not in M: continue
            an=pt(M['foot_'+s],'head'); tb=M.get('toe_'+s); bl=pt(tb,'head') if tb else pt(M['foot_'+s],'tail'); to=pt(tb,'tail') if tb else bl
            d=(bl-an); d.z=0; dn=d.normalized() if d.length>1e-4 else Vector((0,-1,0)); lt=Vector((-dn.y,dn.x,0))
            rz=restz['foot_'+s]; rt=restz.get('toe_'+s,(rz[1],rz[1]))
            if an.z<=rz[0]+0.015*k: sup+=[(an.x-dn.x*0.05*k+lt.x*w,an.y-dn.y*0.05*k+lt.y*w) for w in (-0.03*k,0.03*k)]
            if bl.z<=rt[0]+0.015*k: sup+=[(bl.x+lt.x*w,bl.y+lt.y*w) for w in (-0.045*k,0.045*k)]
            if to.z<=rt[1]+0.02*k: sup+=[(to.x+lt.x*w,to.y+lt.y*w) for w in (-0.03*k,0.03*k)]
        D['sup'].append(_hull(sup))
        if 'root' in M: D['root'].append((MW@P[M['root']].matrix).translation.copy())
    # ---- hinges (elbow, knee): hyperextension, jumps, long full extension
    for s in 'lr':
        for nm,a,b,c,mn in (('elbow','upperarm','forearm','hand',LIM['elbow_min']),('knee','thigh','shin','foot',LIM['knee_min'])):
            if not all(x+'_'+s in M for x in (a,b,c)): continue
            A=D['pos'][M[a+'_'+s]]; Bm=D['pos'][M[b+'_'+s]]; C=D['pos'][M[c+'_'+s]]
            ang=[math.degrees((Bm[i][0]-A[i][0]).angle(C[i][0]-Bm[i][0])) for i in range(n)]
            i=min(range(n),key=lambda j:ang[j])
            if ang[i]<mn: add('hyper',3,nm+' '+s+' locked straight',round(ang[i],1),'>=%d deg'%mn,FR[i])
            st=[abs(ang[j]-ang[j-1]) for j in range(1,n)]
            if st and max(st)>LIM['hinge_step']: j=st.index(max(st)); add('hinge_step',3,nm+' '+s+' angle jump',round(max(st)),'%d deg/frame'%LIM['hinge_step'],FR[j+1])
            L=(B[M[b+'_'+s]].head_local-B[M[a+'_'+s]].head_local).length+(B[M[c+'_'+s]].head_local-B[M[b+'_'+s]].head_local).length
            run=best=0
            for j in range(n):
                run=run+1 if (C[j][0]-A[j][0]).length/max(1e-6,L*MW.to_scale().x)>LIM['stretch'] else 0; best=max(best,run)
            if best>LIM['stretch_run'] and best<n: add('stretch',1,('arm ' if nm=='elbow' else 'leg ')+s+' fully straight for a long run',best,'%d frames'%LIM['stretch_run'])
        for nm,a,b in (('wrist','forearm','hand'),('ankle','shin','foot')):
            if not all(x+'_'+s in M for x in (a,b)): continue
            rr=(B[M[a+'_'+s]].matrix_local.inverted()@B[M[b+'_'+s]].matrix_local).to_quaternion()
            dv=[_sang(rr,D['q'][M[a+'_'+s]][i].inverted()@D['q'][M[b+'_'+s]][i]) for i in range(n)]
            i=max(range(n),key=lambda j:dv[j])
            if dv[i]>LIM['bend_rel']: add('bend',2,nm+' '+s+' rotated far from rest',round(dv[i]),'%d deg'%LIM['bend_rel'],FR[i])
    # ---- speeds and pops
    cls={}
    for r_,lim in (('pelvis','w_pelvis'),):
        if r_ in M: cls[M[r_]]=lim
    if M['spine']: cls[M['spine'][-1]]='w_chest'
    for s in 'lr':
        for r_,lim in (('upperarm','w_limb'),('forearm','w_limb'),('thigh','w_limb'),('shin','w_limb'),('hand','w_hand'),('foot','w_hand')):
            if r_+'_'+s in M: cls[M[r_+'_'+s]]=lim
    for nme,lim in cls.items():
        q=D['q'][nme]; w=[_sang(q[i-1],q[i]) for i in range(1,n)]
        if w and max(w)>LIM[lim]: i=w.index(max(w)); add('speed',2,nme+' angular speed',round(max(w)),'%d deg/frame'%LIM[lim],FR[i+1],nme)
        a=[_sang(q[i]@(q[i-1].inverted()@q[i]),q[i+1]) for i in range(1,n-1)]
        for i in range(1,len(a)-1):
            nb=max(a[i-1],a[i+1])
            if a[i]>LIM['pop'] and a[i]>2.5*nb+4: add('pop',2,nme+' pop',round(a[i],1),'neighbours %.1f'%nb,FR[i+1],nme); break
    # ---- feet: floor, slide
    for s in 'lr':
        if 'foot_'+s not in M: continue
        tb=M.get('toe_'+s); key=M[tb and 'toe_'+s or 'foot_'+s]; pz=[p[0] for p in D['pos'][key]]; rz=restz.get('toe_'+s,restz['foot_'+s])[0]
        i=min(range(n),key=lambda j:pz[j].z)
        if pz[i].z-rz<LIM['floor']*k: add('floor',2,'foot '+s+' below the ground',round(pz[i].z-rz,3),'%.3f m'%(LIM['floor']*k),FR[i])
        sl=0; fr_=''
        for j in range(1,n):
            if pz[j].z<=rz+0.006*k and pz[j-1].z<=rz+0.006*k:
                d=pz[j]-pz[j-1]; d.z=0
                if d.length>sl: sl=d.length; fr_=FR[j]
        if sl>LIM['slide']*k: add('slide',3,'foot '+s+' slides while planted',round(sl*1000,1),'%.0f mm/frame'%(LIM['slide']*k*1000),fr_)
    # ---- balance (COM low-passed, then ZMP against the support polygon)
    if SEG and n>=5:
        com=[c.copy() for c in D['com']]
        for _ in range(2): com=[com[0]]+[(com[i-1]+2*com[i]+com[i+1])/4 for i in range(1,n-1)]+[com[-1]]
        zm=[]; ah=[]; az=[]
        for i in range(1,n-1):
            a=(com[i+1]-2*com[i]+com[i-1])*fps*fps; den=max(2.0,9.81+a.z)
            h=com[i].z-min(p[0].z for s in 'lr' if 'foot_'+s in M for p in [D['pos'][M['foot_'+s]][i]]) if any('foot_'+s in M for s in 'lr') else com[i].z
            zm.append((_margin((com[i].x-h*a.x/den,com[i].y-h*a.y/den),D['sup'][i]) if D['sup'][i] else 0.0,FR[i])); ah.append((math.hypot(a.x,a.y),FR[i])); az.append((a.z,FR[i]))
        z=min(zm); 
        if z[0]<LIM['zmp']*k: add('zmp',3 if z[0]<-0.3*k else 2,'balance: ZMP outside the support',round(z[0],2),'>=%.2f m'%(LIM['zmp']*k),z[1])
        if max(ah)[0]>LIM['com_ah']*k: add('com',2,'COM horizontal acceleration',round(max(ah)[0],1),'%.0f m/s2'%(LIM['com_ah']*k),max(ah)[1])
        if min(az)[0]<LIM['com_az']*k: add('com',2,'COM falls faster than gravity',round(min(az)[0],1),'%.1f m/s2'%(LIM['com_az']*k),min(az)[1])
    # ---- loop seam / travel
    names=[x for x in track if x in D['q']]
    seam=max(_sang(D['q'][x][0],D['q'][x][-1]) for x in names) if names else 0
    trav=(D['pos'][M['pelvis']][-1][0]-D['pos'][M['pelvis']][0][0]) if 'pelvis' in M else Vector(); trav.z=0
    rootm=(D['root'][-1]-D['root'][0]).length if D['root'] else 0.0
    info=dict(frames=n,fps=fps,seam_deg=round(seam,1),pelvis_travel_m=round(trav.length,3),root_travel_m=round(rootm,3),roles=len([r_ for r_ in M if r_ not in ('spine',)])+len(M['spine'])-1)
    if trav.length>0.05*k and rootm<0.3*trav.length: add('drift',2,'pelvis ends %.2f m from its start, root bone does not move'%trav.length,round(trav.length,2),'in-place or root motion')
    elif seam>LIM['seam_deg'] and trav.length<0.05*k: add('seam',1,'start and end poses differ',round(seam,1),'%.0f deg'%LIM['seam_deg'])
    # ---- meshes: limb-in-body and layer pokes
    meshes=[o for o in bpy.data.objects if o.type=='MESH' and any(m.type=='ARMATURE' and m.object==rig for m in o.modifiers) and o.visible_get()]
    reg=_region_of(rig,M); step=mesh_step or max(1,n//40)
    if meshes:
        defb={b.name for b in B if b.use_deform}
        def dom(o):
            gi={g.index:g.name for g in o.vertex_groups}; out=[]; pure=[]
            for v in o.data.vertices:
                ws=[(gi[g.group],g.weight) for g in v.groups if gi.get(g.group) in defb and g.weight>0]
                if not ws: out.append(None); pure.append(False); continue
                out.append(reg(max(ws,key=lambda x:x[1])[0])); pure.append(sum(w for nme,w in ws if reg(nme)=='torso')<0.02)
            return out,pure
        doms={o.name:dom(o) for o in meshes}
        def limbiness(o): r_=doms[o.name][0]; return sum(1 for x in r_ if x and x!='torso')*sum(1 for x in r_ if x=='torso')
        body=max(meshes,key=limbiness); breg,bpure=doms[body.name]; hid=_absent(body,_hidden(body)); HID={o.name:_hidden(o) for o in meshes}
        polys=[list(p.vertices) for p in body.data.polygons]
        FA={R:[p for p in polys if all(breg[i]==R and i not in hid for i in p)] for R in ('torso','armL','armR','legL','legR')}
        pairs=[(a,b) for a,b in (('armL','torso'),('armR','torso'),('armL','armR'),('legL','legR')) if FA[a] and FA[b]]
        jr={'armL':M.get('upperarm_l'),'armR':M.get('upperarm_r'),'legL':M.get('thigh_l'),'legR':M.get('thigh_r')}
        pp=rig.data.pose_position; rig.data.pose_position='REST'; bpy.context.view_layer.update()
        rest={o.name:_evco(o) for o in meshes}
        lay=[]; headb=M.get('head')
        for a in meshes:
            if len(a.data.vertices)<80: continue
            if headb and sum(1 for v in a.data.vertices if any(a.vertex_groups[g.group].name==headb and g.weight>0.5 for g in v.groups))>0.95*len(a.data.vertices): continue   # teeth, eyes, brows, hair: inside or on the head, not a clothing layer
            ha=HID[a.name]
            for b in meshes:
                if a is b or len(b.data.polygons)<40: continue
                vp=[list(p.vertices) for p in b.data.polygons if not any(i in HID[b.name] for i in p.vertices)]
                if len(vp)<40: continue
                t=BVHTree.FromPolygons(rest[b.name],vp); pr=[]
                for i,p in enumerate(rest[a.name]):
                    if i in ha: continue
                    h=t.find_nearest(p,0.03*k)
                    if h[0] is not None: pr.append((i,(p-h[0]).dot(h[1])))
                if len(pr)>=max(20,0.05*len(rest[a.name])): lay.append((len(pr),a,b,pr,vp))
        lay=sorted(lay,key=lambda x:-x[0])[:8]
        rig.data.pose_position=pp; bpy.context.view_layer.update()
        agg={}
        for f in FR[::step]:
            sc.frame_set(f); bc=_evco(body); trees={R:BVHTree.FromPolygons(bc,FA[R]) for R in FA if FA[R]}
            for a,b in pairs:
                cnt=0; mx=0; jp=MW@P[jr[a]].head if jr[a] else None; jd=(0.13 if a.startswith('arm') else 0.22)*k
                for i,R in enumerate(breg):
                    if R!=a or not bpure[i] or i in hid: continue
                    if jp is not None and (bc[i]-jp).length<jd: continue
                    h=trees[b].find_nearest(bc[i],0.08*k)
                    if h[0] is None: continue
                    s_=(bc[i]-h[0]).dot(h[1])
                    if s_<-0.01*k: cnt+=1; mx=max(mx,-s_)
                g_=agg.setdefault(('pen',a+' in '+b),[0,0.0,0,None])
                if mx>g_[1]: g_[1]=mx; g_[3]=f
                g_[0]=max(g_[0],cnt); g_[2]+= 1 if (mx>LIM['pen_depth']*k and cnt>=LIM['pen_count']) else 0
            co={}
            for _,a,b,pr,vp in lay:
                for o in (a,b):
                    if o.name not in co: co[o.name]=bc if o is body else _evco(o)
                t=BVHTree.FromPolygons(co[b.name],vp); cnt=0; mx=0
                for i,s0 in pr:
                    h=t.find_nearest(co[a.name][i],0.15*k)
                    if h[0] is None: continue
                    s_=(co[a.name][i]-h[0]).dot(h[1])
                    if (s0<=0 and s_>LIM['poke_tol']*k) or (s0>0 and s_<-LIM['poke_tol']*k): cnt+=1; mx=max(mx,abs(s_))
                g_=agg.setdefault(('poke',a.name+' through '+b.name),[0,0.0,0,None])
                if mx>g_[1]: g_[1]=mx; g_[3]=f
                g_[0]=max(g_[0],cnt); g_[2]+= 1 if (mx>LIM['pen_depth']*k and cnt>=LIM['pen_count']) else 0
        for (code,nm),g_ in agg.items():
            if g_[2]>0: add(code,3 if code=='pen' else 2,nm,'%.1f cm, %d verts, %d bad frames'%(g_[1]*100,g_[0],g_[2]),'%.1f cm'%(LIM['pen_depth']*k*100),g_[3])
        info['body_mesh']=body.name; info['layer_pairs']=len(lay); info['mesh_step']=step
    ad.action=old[0]
    if old[1] is not None:
        try: ad.action_slot=old[1]
        except Exception: pass
    sc.frame_set(old[2])
    F.sort(key=lambda x:-x['sev'])
    if verbose:
        print('== DOCTOR %s | %d frames @%g fps | rig %s (%d roles mapped) | pelvis travel %.2f m, root %.2f m | %d findings'%(act.name,n,fps,rig.name,info['roles'],info['pelvis_travel_m'],info['root_travel_m'],len(F)))
        for x in F: print('  [%d] %-10s %s: %s (limit %s)%s\n        cause: %s\n        fix:   %s'%(x['sev'],x['code'],x['title'],x['value'],x['limit'],(' @f%s'%x['frame']) if x['frame']!='' else '',x['cause'],x['fix']))
        if not F: print('  clean: nothing above the thresholds')
    return dict(findings=F,info=info,map=M)
def diagnose_all(rig=None, mesh_step=None):
    rig=rig or find_rig(); out={}
    for a in bpy.data.actions:
        try: is_rig=any('pose.bones' in fc.data_path for L in a.layers for s_ in L.strips for cb in s_.channelbags for fc in cb.fcurves)
        except Exception: is_rig=any('pose.bones' in fc.data_path for fc in getattr(a,'fcurves',[]))
        if not is_rig: continue
        r_=diagnose(a.name,rig,mesh_step,verbose=False); out[a.name]=r_
        print('%-36s %3d frames  sev3:%d sev2:%d sev1:%d  %s'%(a.name,r_['info']['frames'],sum(1 for x in r_['findings'] if x['sev']==3),sum(1 for x in r_['findings'] if x['sev']==2),sum(1 for x in r_['findings'] if x['sev']==1),', '.join(sorted(set(x['code'] for x in r_['findings'])))))
    return out
