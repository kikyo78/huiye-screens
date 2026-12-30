using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaFeiYu
{
    /// <summary>Local additive rotations for the open waves, ribbon and dress.
    /// External motion is sampled at the head and pelvis. A camera orbit is not a force.
    /// Bring the rig back to its animation pose before the next Animator evaluation.
    /// 大肥鱼移植：P09 WhaleDynamics 原样，只去掉 Update/LateUpdate。叠加在 Animator 本帧结果上（Step 开头先 Restore 自己上一帧写的增量），
    /// 由 FishCharacter.Tick 在页面 Draw 开头调用。</summary>
    [DisallowMultipleComponent]
    public sealed partial class FishDynamics : MonoBehaviour
    {
        [Range(0,1)] public float weight=.85f;
        [Range(0,1)] public float hair=1f, skirt=.9f;
        [Header("Rear layers / secondary motion")]
        [Range(0,1)] public float mainLayer=.65f,centre=1;
        [Range(0,1)] public float sweepL=.9f,sweepR=.9f;
        [Range(0,1)] public float waveL=.9f,waveR=.9f;
        [Range(0,1)] public float wisps=1;
        public bool limits=true;
        /// <summary>裙子由 FishSkirt 接手（FishCharacter 每帧写）：腿把裙子顶开那一项这里就不算了。swing：8 条褶、8 段下摆这一帧往外摆几度，给它当输入。</summary>
        [NonSerialized] public bool collided;public readonly float[] swing=new float[16];
        public Vector3 breeze;
        public float HairOffset {get;private set;}
        public float SkirtOffset {get;private set;}
        public int DrivenCount => drives==null?0:drives.Count;
        enum Zone { Back,Side,Wisp,End,Tendril,Bang,Bow,Pleat,Hem,Apron }
        sealed class Drive {
            public Transform node;
            public Quaternion basis,previous,written;
            public bool changed;
            public float side,rank,amplitude,frequency,radial;
            public int layer;
            public Zone zone;
            public Vector3 x,v;
            public void Restore(){
                if(changed && node) {
                    // The transform stores a normalised quaternion. A dot test close
                    // to 1 can fail even when all four components are identical.
                    Quaternion q=node.localRotation;
                    if(Mathf.Abs(q.x-written.x)+Mathf.Abs(q.y-written.y)+Mathf.Abs(q.z-written.z)+Mathf.Abs(q.w-written.w)<.00002f)
                        node.localRotation=previous;
                }
                changed=false;
            }
            public void Solve(Vector3 ideal,float dt,bool snap,float gain) {
                ideal=Vector3.ClampMagnitude(ideal,amplitude);
                if(snap){ x=ideal;v=Vector3.zero; }
                else if(dt>0){
                    // Closed-form damped oscillator, held input for this interval.
                    // Roots settle without ringing. Only the last bend has a soft return.
                    float damping=zone>=Zone.Pleat?.64f:zone==Zone.End?.54f:rank>=1?.69f:.86f;
                    float a=damping*frequency,b=frequency*Mathf.Sqrt(1-damping*damping);
                    float e=Mathf.Exp(-a*dt),c=Mathf.Cos(b*dt),s=Mathf.Sin(b*dt)/b;
                    Vector3 u=x-ideal,oldV=v;
                    x=ideal+e*(u*c+(oldV+u*a)*s);
                    v=e*(oldV*c-(a*oldV+frequency*frequency*u)*s);
                    if(x.sqrMagnitude>amplitude*amplitude){
                        x=x.normalized*amplitude;
                        v-=x.normalized*Mathf.Max(0,Vector3.Dot(v,x.normalized));
                    }
                }
                previous=node.localRotation;
                var add=Quaternion.Euler(x*gain);
                written=basis*add*Quaternion.Inverse(basis)*previous;
                if(gain>.00001f && x.sqrMagnitude>.0000002f){node.localRotation=written;written=node.localRotation;changed=true;}
            }
        }
        struct Frame {
            Vector3 previous,velocity;
            Quaternion rotation;
            public Vector3 force;
            public float turn;
            public Vector3 spinRate;
            public float vertical;
            public bool reset;
            bool ready;
            public void Read(Transform t,Transform root,float dt,bool snap){
                reset=false;
                if(snap||!ready||(t.position-previous).sqrMagnitude>.64f||Quaternion.Angle(t.rotation,rotation)>82){
                    previous=t.position;rotation=t.rotation;velocity=force=spinRate=Vector3.zero;turn=vertical=0;ready=reset=true;
                    return;
                }
                if(dt<.00001f)return;
                var speed=(t.position-previous)/dt;
                var acc=root.InverseTransformVector((speed-velocity)/dt);
                var delta=t.rotation*Quaternion.Inverse(rotation);
                if(delta.w<0)delta=new Quaternion(-delta.x,-delta.y,-delta.z,-delta.w);
                var spin=root.InverseTransformDirection(new Vector3(delta.x,delta.y,delta.z))*(2f/dt);
                float ease=1-Mathf.Exp(-dt*12);
                spinRate=Vector3.Lerp(spinRate,Vector3.ClampMagnitude(spin,6),1-Mathf.Exp(-dt*21));
                vertical=Mathf.Lerp(vertical,Mathf.Clamp(acc.y,-9,9),1-Mathf.Exp(-dt*18));
                turn=Mathf.Lerp(turn,Mathf.Clamp(-spin.y*1.5f,-2,2),ease);
                var lag=new Vector3(-acc.x-spin.z*.85f,0,-acc.z+spin.x*.9f);
                force=Vector3.Lerp(force,Vector3.ClampMagnitude(lag,3.4f),ease);
                previous=t.position;rotation=t.rotation;velocity=speed;
            }
        }
        Frame crown,hips;
        // One moving sheet, read at three distances from the scalp. Drive the
        // curl from the previous section instead of applying the same impulse
        // independently at every joint. The inner petals share the same timing.
        Vector3 roots,body,ends;
        void Propagate(Vector3 input,float dt,bool snap){
            if(snap){roots=body=ends=input;return;}
            if(dt<=0)return;
            int count=Mathf.CeilToInt(dt*150);
            float h=dt/count,r=1-Mathf.Exp(-36*h),b=1-Mathf.Exp(-21*h),e=1-Mathf.Exp(-14*h);
            for(int j=0;j<count;j++){
                roots+=(input-roots)*r;
                body+=(roots-body)*b;
                ends+=(body-ends)*e;
            }
        }
        Transform head,hip,armLeft,armRight,legLeft,legRight;
        List<Drive> drives;
        Vector3 headUp,hipUp;
        float clock;
        void OnEnable(){ Bind(); }
        void OnDisable(){Clear();}
        public void Restore(){
            ReleaseAir();
            if(drives!=null)foreach(var d in drives)d.Restore();
        }
        public void Clear(){
            Restore();crown=hips=default;clock=HairOffset=SkirtOffset=0;
            ResetAir();
            if(drives!=null)foreach(var d in drives)d.x=d.v=Vector3.zero;
        }
        [SerializeField,HideInInspector] Transform[] bindNode;
        [SerializeField,HideInInspector] Vector3[] bindPos;
        [SerializeField,HideInInspector] Quaternion[] bindRot;
        /// <summary>有没有记过绑定姿势。</summary>
        public bool HasBind=>bindNode!=null&&bindNode.Length>0;
        /// <summary>搭预制体时在绑定姿势下调一次（FishSetup、FishCharSetup）。Bind 取「头朝上」和各骨的轴时先摆回这个姿势，
        /// 预制体存的是打字还是站着都不影响。</summary>
        public void CaptureBind(){
            bindNode=Array.FindAll(GetComponentsInChildren<Transform>(true),t=>t!=transform);
            bindPos=Array.ConvertAll(bindNode,t=>t.localPosition);bindRot=Array.ConvertAll(bindNode,t=>t.localRotation);
        }
        public void Bind(){
            if(drives!=null)return;
            if(!HasBind){BindHere();return;}
            var p=Array.ConvertAll(bindNode,t=>t?t.localPosition:default);var r=Array.ConvertAll(bindNode,t=>t?t.localRotation:default);
            for(int i=0;i<bindNode.Length;i++)if(bindNode[i])bindNode[i].SetLocalPositionAndRotation(bindPos[i],bindRot[i]);
            BindHere();
            for(int i=0;i<bindNode.Length;i++)if(bindNode[i])bindNode[i].SetLocalPositionAndRotation(p[i],r[i]);
        }
        void BindHere(){
            var all=GetComponentsInChildren<Transform>(true);
            Transform Find(string key)=>Array.Find(all,t=>t.name==key);
            head=Find("Head");hip=Find("Hips");if(!head||!hip)return;
            headUp=head.InverseTransformDirection(transform.up);
            hipUp=hip.InverseTransformDirection(transform.up);
            armLeft=Find("Forearm.L");armRight=Find("Forearm.R");
            legLeft=Find("Shin.L");legRight=Find("Shin.R");
            drives=new List<Drive>(50);
            void Add(string key,Zone z,float s,float rank,float limit,float spring,float angle=0){
                Transform t=Find(key);
                if(!t)return;
                drives.Add(new Drive{node=t,basis=Quaternion.Inverse(t.parent.rotation)*transform.rotation,
                    layer=key.StartsWith("Mantle",StringComparison.Ordinal)?1:key=="CurlEnd.C"?2:
                     key.StartsWith("Inside",StringComparison.Ordinal)?(key.EndsWith(".L",StringComparison.Ordinal)?3:4):
                     key.StartsWith("Outside",StringComparison.Ordinal)||key.StartsWith("Fold",StringComparison.Ordinal)?(key.EndsWith(".L",StringComparison.Ordinal)?5:6):
                     z==Zone.Wisp?7:0,zone=z,side=s,rank=rank,amplitude=limit,frequency=spring,radial=angle});
            }
            Add("Tuft2",Zone.Tendril,0,1,6,14);Add("Tuft3",Zone.Tendril,0,2,8,11);
            Add("MantleRoot",Zone.Back,0,0,1.2f,18);Add("MantleBody",Zone.Back,0,1,1.5f,16);Add("MantleEnd",Zone.End,0,2,2f,13);
            Add("CurlEnd.C",Zone.End,0,2,4,12);
            foreach(string suffix in new[]{".L",".R"}){
                float s=Mathf.Sign(transform.InverseTransformPoint(Find("Locks"+suffix).position).x);
                void Pair(string key,Zone z,float r,float limit,float spring)=>Add(key+suffix,z,s,r,limit,spring);
                Pair("Fringe",Zone.Bang,0,.49f,23);Pair("FringeEnd",Zone.Bang,1,1.2f,19);
                Pair("Temple",Zone.Side,0,1.2f,19);Pair("CheekLock",Zone.Side,1,2.6f,15);
                Pair("Bow",Zone.Bow,0,2,18);
                foreach(string k in new[]{"Inside","Outside"}){
                    Pair(k,Zone.Back,0,4.6f,k=="Inside"?16:15);
                    Pair(k+"Mid",Zone.Back,1,4.5f,13);
                    Pair(k+"End",Zone.End,2,5.4f,11);
                }
                Pair("Fold",Zone.End,2,5.1f,13);
                Pair("Wisp",Zone.Wisp,0,3.4f,14);Pair("WispEnd",Zone.Wisp,1,5.6f,11);
            }
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI*.25f;
                Add("Pleat"+i.ToString("00"),Zone.Pleat,Mathf.Sin(a),0,3.1f,17,a);
                Add("Hem"+i.ToString("00"),Zone.Hem,Mathf.Sin(a),1,4.7f,13,a);
            }
            Add("Apron.C",Zone.Apron,0,0,2,20);
            Add("Apron.L",Zone.Apron,1,0,2,19);Add("Apron.R",Zone.Apron,-1,0,2,19);
            BindAir(all);
        }
        float Sleeve(Transform t){
            if(!t)return 0;
            var p=transform.InverseTransformPoint(t.position);
            return Mathf.InverseLerp(.16f,.237f,Mathf.Abs(p.x))*Mathf.InverseLerp(-.14f,.015f,p.z);
        }
        float StepReach(Transform t,float a){
            if(!t)return 0;
            var p=transform.InverseTransformPoint(t.position);
            return Mathf.InverseLerp(.09f,.17f,p.x*Mathf.Sin(a)-p.z*Mathf.Cos(a));
        }
        // Pose feedback from the sample, in root space. Animator rigs work with
        // just the motion sensors and can optionally add their own wind.
        public void Step(float dt,bool snap,float sway,float lift,float ripple){
            Bind();if(!head||!hip||!enabled)return;
            Restore();
            if(dt>.18f){snap=true;dt=0;}
            dt=Mathf.Max(dt,0);
            crown.Read(head,transform,dt,snap);
            hips.Read(hip,transform,dt,snap);
            clock=snap?0:clock+dt;
            var down=Physics.gravity.sqrMagnitude>.0001f?Physics.gravity.normalized:Vector3.down;
            var angle=transform.InverseTransformDirection(head.TransformDirection(headUp)+down);
            var tilt=transform.InverseTransformDirection(hip.TransformDirection(hipUp)+down);
            Vector3 wind=ReadAir(dt,snap||crown.reset||hips.reset,sway,lift,ripple);
            // In character space, +Z is behind the head. A turn to the left
            // drags the blanket towards the opposite side. Vertical braking
            // loads the lower arc and the outside tips open a little.
            var spin=crown.spinRate;
            float weightedTurn=-spin.y*2.06f;
            float dragX=crown.force.x*.76f+wind.x+angle.x*10.6f+weightedTurn-.54f*spin.z;
            float dragBack=crown.force.z*.60f+wind.z+angle.z*4.8f+spin.x*.48f;
            float load=crown.vertical*.49f+.57f*Mathf.Abs(spin.y);
            Propagate(new Vector3(dragX,load,dragBack),dt,snap||crown.reset);
            var dressFlow=hips.force+wind*.37f+tilt*4;
            float sL=Sleeve(armLeft),sR=Sleeve(armRight);
            float blend=Mathf.Clamp01(weight);
            HairOffset=SkirtOffset=0;
            foreach(var d in drives){
                var z=d.zone;
                bool cloth=z>=Zone.Pleat;
                float s=d.side;
                var flow=d.rank<.5f?roots:d.rank<1.5f?body:ends;
                float x=flow.x+.19f*sway;
                float p=-flow.z+.24f*lift;
                float wave=ripple+.25f*s*sway;
                float lag=d.rank*.4f+1;
                Vector3 aim;
                if(cloth){
                    float a=d.radial,cs=Mathf.Cos(a);
                    float force=dressFlow.x+1.84f*sway;
                    float axial=dressFlow.z;
                    float swirl=hips.turn+.52f*ripple;
                    // Keep the tail opening near the centre of the back fixed.
                    float free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1,-.52f,cs));
                    float contact=limits&&!collided?Mathf.Max(StepReach(legLeft,a),StepReach(legRight,a)):0;
                    float flare=contact*2.75f+.46f*(wave*s+Mathf.Abs(sway))+.32f*lift;
                    aim=new Vector3(-axial+flare*cs,swirl,force+flare*s)*free*lag;
                    if(z==Zone.Apron)aim=new Vector3(Mathf.Max(0,.63f*lift-.35f*axial+.26f*Mathf.Abs(wave)),.22f*swirl,.33f*force);
                }else if(z==Zone.Bang)aim=new Vector3(Mathf.Max(0,p)*.19f,0,x*.23f)*lag;
                else if(z==Zone.Side)aim=new Vector3(Mathf.Max(-.2f,p*.27f),-.13f*x,(x*.255f+.14f*s*wave)*lag);
                else if(z==Zone.Bow)aim=new Vector3(p*.56f,x*.39f,x*.45f+s*wave);
                else if(z==Zone.Tendril)aim=new Vector3(-p*1.62f,-x*1.45f,-2.1f*x)*lag;
                else {
                    float loose=z==Zone.Wisp?1.04f:z==Zone.End?1f:d.rank>.5f?.82f:.61f;
                    float yaw=.24f*x+.13f*s*wave;
                    float repel=limits?(s>0?sL:sR):0;
                    float spread=Mathf.Clamp(flow.y,-2.55f,2.55f)*(.26f+.32f*d.rank);
                    float move=p-.75f*repel-.26f*Mathf.Abs(x)-Mathf.Abs(spread)*.82f;
                    if(limits)move=Mathf.Clamp(move,-2.93f,1.12f);
                    aim=new Vector3(move,yaw,x+.19f*wave*s+.54f*s*repel+s*spread)*loose*lag;
                }
                float gain=blend*Mathf.Clamp01(cloth?skirt:hair);
                switch(d.layer){
                    case 1: gain*=mainLayer;break;
                    case 2: gain*=centre;break;
                    case 3: gain*=sweepL;break;
                    case 4: gain*=sweepR;break;
                    case 5: gain*=waveL;break;
                    case 6: gain*=waveR;break;
                    case 7: gain*=wisps;break;
                }
                d.Solve(aim,dt,snap||(cloth?hips.reset:crown.reset),gain);
                float influence=d.x.magnitude*gain;
                if(cloth&&z!=Zone.Apron)swing[(z==Zone.Hem?8:0)+Mathf.RoundToInt(d.radial/(Mathf.PI*.25f))]=(d.x.x*Mathf.Cos(d.radial)+d.x.z*Mathf.Sin(d.radial))*gain;
                if(cloth)SkirtOffset=Mathf.Max(SkirtOffset,influence);
                else HairOffset=Mathf.Max(HairOffset,influence);
            }
            FloatLayers(blend);
        }
    }
}
