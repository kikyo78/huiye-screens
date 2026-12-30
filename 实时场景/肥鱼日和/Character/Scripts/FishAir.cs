using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DaFeiYu {
    // Inputs are in the character frame. The three filtered samples travel
    // along a lock from the shoulder to the last bend, independently of FPS.
    public sealed partial class FishDynamics {
        [NonSerialized] public Vector3 accent;
        public float HairTravel {get; private set;}
        public float HemTravel {get; private set;}
        public float HairLift {get; private set;}
        public float HemLift {get; private set;}
        enum Stream { Core, Sweep, Outer, Lining, Temple, Hook, Gather, Edge, Bib }
        sealed class Offset {
            public Transform t;
            public Stream group;
            public int band;
            public float side, angle;
            Vector3 was, output;
            bool modified;
            public void Put(Transform root, Vector3 direction){
                if(!t || direction.sqrMagnitude<1e-13f)return;
                was=t.localPosition;
                t.localPosition=was+t.parent.InverseTransformVector(root.TransformVector(direction));
                output=t.localPosition;modified=true;
            }
            public void Remove(){
                if(modified && t && (t.localPosition-output).sqrMagnitude<1e-13f)t.localPosition=was;
                modified=false;
            }
        }
        List<Offset> flexible;
        void BindAir(Transform[] rig){
            flexible=new List<Offset>(48);
            void Link(string name,Stream group,int band,float side=0,float angle=0){
                var t=Array.Find(rig,v=>v.name==name);
                if(t)flexible.Add(new Offset{t=t,group=group,band=band,side=side,angle=angle});
            }
            void Chain(Stream group,string a,string b,string c,float side=0){
                Link(a,group,0,side);Link(b,group,1,side);Link(c,group,2,side);
            }
            Chain(Stream.Core,"Cascade","Waves","CurlEnd.C");
            Chain(Stream.Lining,"MantleRoot","MantleBody","MantleEnd");
            foreach(var key in new[]{".L",".R"}){
                float s=key==".L"?1:-1;
                Chain(Stream.Sweep,"Inside"+key,"InsideMid"+key,"InsideEnd"+key,s);
                Chain(Stream.Outer,"Outside"+key,"OutsideMid"+key,"OutsideEnd"+key,s);
                Chain(Stream.Temple,"Locks"+key,"Tips"+key,"Fold"+key,s);
                Link("Wisp"+key,Stream.Hook,1,s);Link("WispEnd"+key,Stream.Hook,2,s);
            }
            for(int i=0;i<8;i++){
                float a=i*PI*.25f;
                Link("Pleat"+i.ToString("00"),Stream.Gather,0,Sin(a),a);
                Link("Hem"+i.ToString("00"),Stream.Edge,2,Sin(a),a);
            }
            Link("Apron.C",Stream.Bib,1);Link("Apron.L",Stream.Bib,1,1);Link("Apron.R",Stream.Bib,1,-1);
        }
        void ReleaseAir(){if(flexible!=null)foreach(var f in flexible)f.Remove();}
        struct Filter {
            public Vector3 x,v;
            public void Move(Vector3 target,float dt,float speed,float loss,bool snap){
                if(snap){x=target;v=Vector3.zero;return;}
                float a=loss*speed,b=speed*Sqrt(1-loss*loss);
                float c=Cos(b*dt),s=Sin(b*dt)/b,m=Exp(-a*dt);
                var d=x-target;
                x=target+m*(c*d+s*(v+a*d));
                v=m*(c*v-s*(a*v+d*speed*speed));
            }
        }
        Filter topFlow,midFlow,endFlow,clothFlow,edgeFlow;
        void ResetAir(){
            topFlow=midFlow=endFlow=clothFlow=edgeFlow=default;accent=Vector3.zero;
            HairTravel=HemTravel=HairLift=HemLift=0;
        }
        Vector3 ReadAir(float dt,bool snap,float sway,float lift,float ripple){
            var gust=Vector3.ClampMagnitude(transform.InverseTransformDirection(breeze),2.6f);
            float strength=Clamp01(gust.magnitude*.53f);
            float flutter=Sin(6.75f*clock+.8f)+.46f*Sin(11.3f*clock+.23f);
            float wind=gust.x*(.51f+.073f*flutter)+gust.z*.09f;
            var spin=crown.spinRate;
            float inertia=Clamp(-.102f*spin.y-.082f*spin.z+.058f*crown.force.x,-.52f,.52f);
            float energy=Clamp01(.122f*spin.magnitude+.026f*Abs(crown.vertical)+.048f*Abs(hips.vertical));
            var a=accent+new Vector3(wind+inertia+.148f*sway,
                .64f*strength+.23f*Max(0,gust.y)+energy+.18f*Abs(lift),
                .35f*strength+.16f*gust.z+.31f*energy);
            a.x=Clamp(a.x,-1.2f,1.2f);a.y=Clamp(a.y,0,1.38f);a.z=Clamp(a.z,0,1.05f);
            int n=Max(1,CeilToInt(dt*120));
            for(int i=0;i<n;i++){
                float tick=dt/n;
                topFlow.Move(a,tick,35,.88f,snap);
                midFlow.Move(topFlow.x,tick,23,.69f,snap);
                endFlow.Move(midFlow.x,tick,16,.52f,snap);
                var b=new Vector3(wind*.86f+.20f*sway+.15f*hips.turn+.45f*accent.x,
                    strength*.62f+.12f*Abs(ripple)+.35f*energy+.78f*accent.y, .23f*strength+.18f*accent.z);
                clothFlow.Move(b,tick,29,.79f,snap);
                edgeFlow.Move(clothFlow.x,tick,19,.58f,snap);
            }
            // The first pass still provides the natural rotations at the hinge.
            return new Vector3(.78f*topFlow.x.x,.18f*gust.y,.22f*gust.z);
        }
        void FloatLayers(float blend){
            HairTravel=HemTravel=HairLift=HemLift=0;
            if(flexible==null||blend<.0001f)return;
            float g=blend*Clamp01(hair),c=blend*Clamp01(skirt);
            foreach(var f in flexible){
                float side=f.side;
                if(f.group==Stream.Bib){
                    // Inherit the pleat, then follow the upper part of the moving hem.
                    // The lower lace floats over the front panel on its own arc.
                    var a=edgeFlow.x;
                    float puff=Abs(a.x)+Max(0,a.y);
                    f.Put(transform,new Vector3(3.9f*a.x,2.3f*Max(0,a.y),-5.9f*puff)*(.001f*c));
                    continue;
                }
                if(f.group>=Stream.Gather){
                    bool edge=f.group==Stream.Edge;
                    var a=edge?edgeFlow.x:clothFlow.x;
                    float front=Cos(f.angle);
                    float free=SmoothStep(0,1,InverseLerp(-.98f,-.20f,front));
                    float amp=free*c*(edge?1:.053f+.16f*front*front);
                    float flutter=Sin(clock*7.5f+f.angle*1.85f-.67f)*(edge?.24f:.091f);
                    float lift=Max(0,a.y)*(.91f+flutter)+Max(0,a.x*side)*.32f;
                    // A travelling fold. The centre-back vent is anchored.
                    var d=new Vector3(11.8f*a.x+side*2.5f*lift,16.8f*lift,-front*1.9f*lift)*(.001f*amp);
                    f.Put(transform,d);
                    swing[(edge?8:0)+RoundToInt(f.angle/(PI*.25f))]+=((d.x*Sin(f.angle)-d.z*front)*.83f+d.y*.56f)*(edge?308:661);   // 挪了多少折成角度：褶一节长 .087，下摆两节长 .186
                    HemTravel=Max(HemTravel,Abs(d.x));HemLift=Max(HemLift,d.y);
                    continue;
                }
                int j=f.band;
                var w=j==0?topFlow.x:j==1?midFlow.x:endFlow.x;
                float ratio=j==0?.125f:j==1?.365f:.51f;
                float gain=f.group==Stream.Core?centre:f.group==Stream.Sweep?(side>0?sweepL:sweepR):
                    f.group==Stream.Outer?(side>0?waveL:waveR):f.group==Stream.Lining?mainLayer:wisps;
                bool shortLock=f.group==Stream.Temple||f.group==Stream.Hook;
                float speed=Max(0,w.y);
                float lag=Sin(6.8f*clock-1.12f*j+2.04f*side);
                float sideways=58*w.x;
                float height=Max(0,speed*35+7*Abs(w.x));
                float behind=Max(0,31*w.z+6*speed);
                if(shortLock){
                    float flutter=Sin(clock*9.8f+.84f*side-j*.86f);
                    float lean=Max(0,-side*w.x);
                    sideways=(.76f*w.x+.61f*side*lean)*53+side*speed*(14+lag*6);
                    height=Max(0,speed*(38+7*flutter)+11*Abs(w.x));
                    behind+=speed*11;
                    if(f.group==Stream.Hook){
                        sideways+=side*speed*(7+6*flutter);
                        height+=speed*(9+5*lag);
                    }
                }else if(f.group==Stream.Lining){
                    sideways*=.55f;height*=1.17f;behind*=.63f;
                }else{
                    float extension=f.group==Stream.Outer?(j==2?1:.15f):.15f;
                    sideways+=extension*side*speed*(10+3*lag);
                    height+=extension*speed*(3+4*lag);
                    // The centre petals ride over the lateral return at the shoulder.
                    // The shared lift is strongest on a fast turn or a jump.
                    behind+=extension*3*speed;
                    if(j<2 && f.group!=Stream.Outer)behind+=21*speed;
                }
                var drift=new Vector3(sideways,height,behind)*(.001f*ratio*g*Clamp01(gain));
                f.Put(transform,drift);
                HairTravel=Max(HairTravel,Abs(drift.x));HairLift=Max(HairLift,drift.y);
            }
        }
    }
}
