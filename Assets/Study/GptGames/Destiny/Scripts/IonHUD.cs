using UnityEngine;
namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        sealed class HitNumber { public int value;public bool head,storm;public Vector3 p;public float time; }
        readonly System.Collections.Generic.List<HitNumber> hitscan=new();
        GUIStyle font;
        Font face;
        float W,H;
        static readonly Color White=new Color(.94f,.985f,1),Cyan=new Color(.27f,.94f,1),Gold=new Color(1,.803f,.36f),Red=new Color(1,.285f,.123f),Panel=new Color(.024f,.069f,.115f,.82f);
        static readonly Color Violet=new Color(.77f,.66f,1f);
        void OnDestroy(){if(face)Destroy(face);if(sprites)Destroy(sprites);if(ash)Destroy(ash);if(beams)Destroy(beams);}
        static Color Fade(Color c,float a){c.a=a;return c;}
        void Box(float x,float y,float w,float h,Color c){
            GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        }
        void Label(string s,float x,float y,int size,Color c,bool center=false,bool bold=false){
            font.fontSize=size;font.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            font.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            Rect a=new Rect(x-(center?290:0),y-size,580,size*2);
            GUI.color=new Color(.01f,.02f,.05f,.86f*c.a);a.position+=Vector2.one;GUI.Label(a,s,font);
            a.position-=Vector2.one;GUI.color=c;GUI.Label(a,s,font);
        }
        void Diamond(float x,float y,float s,Color c){
            var m=GUI.matrix;GUIUtility.RotateAroundPivot(45,new Vector2(x,y));Box(x-s/2,y-s/2,s,s,c);
            if(s>9)Box(x-s/2+2,y-s/2+2,s-4,s-4,Panel);
            GUI.matrix=m;
        }
        void Skill(float x,float y,string key,string name,float t,string cooldown,Color accent){
            Color c=t>=.999f?accent:Fade(White,.66f);
            Diamond(x,y,39,c);Label(key,x,y,22,c,true,true);Label(name,x+37,y-8,16,White);
            Box(x+38,y+10,72,3,Fade(White,.25f));Box(x+38,y+10,72*t,3,c);
            if(t<.999f)Label(cooldown,x+38,y+24,11,c);
        }
        void OnGUI(){
            if(Event.current.type!=EventType.Repaint||!sight)return;
            if(font==null){
                face=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Noto Sans CJK SC","Droid Sans Fallback","Arial"},24);
                font=new GUIStyle(GUI.skin.label){wordWrap=false,padding=new RectOffset()};
                if(face)font.font=face;font.normal.textColor=Color.white;
            }
            var matrix=GUI.matrix;var old=GUI.color;
            float s=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            W=Screen.width/s;H=Screen.height/s;float x=W*.5f,y=H*.5f;
            GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            if(inspecting){
                Box(36,44,293,84,Panel);Box(36,44,4,84,Cyan);
                Label("子午线  /  07     ·     先遣队员",57,68,17,Cyan);
                Label("霜行者    MK. II",57,103,23,White,false,true);
                Box(x-244,H-68,488,38,Panel);
                Label("左键拖动旋转     ·     滚轮缩放     ·     V / Esc 返回",x,H-50,16,White,true);
                GUI.matrix=matrix;GUI.color=old;return;
            }
            if(wound>0)Box(0,0,W,H,new Color(1,.14f,.04f,wound*.49f));
            Box(34,35,277,81,Panel);Box(34,35,3,81,Cyan);Diamond(62,59,14,Cyan);Diamond(62,59,5,White);
            Label("子午线   /   07   ·   冰原中继站",84,59,17,White,false,true);
            Box(52,79,242,1,Fade(White,.24f));
            Label("防守波次    0"+Round+" / 03       已击破    "+Kills+" / 16",53,96,15,Cyan);
            Box(x-186,32,372,13,Panel);Box(x-183,35,366*(shield/Shield),7,shield>0?Cyan:Red);
            Box(x-181,48,362,4,Panel);Box(x-181,48,362*hp/HP,4,hp<46?Red:White);
            if(boss&&boss.Alive){
                Label("重 装 守 卫   /   阿 特 拉 斯",x,83,18,White,true,true);
                Box(x-245,103,490,9,Panel);Box(x-242,105,484*boss.hp/boss.maxHP,5,Gold);
            }
            foreach(var e in foes){
                if(!e||!e.Alive)continue;
                var v=sight.WorldToScreenPoint(e.core.position+Up*(e.Boss?1.66f:e.Air?.96f:1.22f));
                float px=v.x/s,py=H-v.y/s;
                if(v.z<0||px<20||px>W-20||py<20||py>H){
                    var d=Quaternion.Inverse(motor.transform.rotation)*(e.Center-Eye);
                    float a=Mathf.Atan2(d.x,d.z);Diamond(x+Mathf.Sin(a)*185,y-Mathf.Cos(a)*165,7,Red);
                }else if(!e.Boss&&Clear(Eye,e.core.position)){
                    float length=Mathf.Clamp(1140/v.z,44,86);
                    Box(px-length*.5f-2,py-2,length+4,7,Panel);Box(px-length*.5f,py,length*e.hp/e.maxHP,3,Red);
                    if(e.wind>0)Diamond(px,py-12,6,Gold);
                }
            }
            foreach(var num in hitscan){
                float t=(clock-num.time)/.55f;
                var pos=sight.WorldToScreenPoint(num.p+Up*(.19f+t*.93f));
                if(pos.z>0)Label(num.value.ToString(),pos.x/s+22+21*t,H-pos.y/s-12,num.head?23:17,Fade(num.storm?Violet:num.head?Gold:White,1-t*t),true,true);
            }
            Box(x-2,y-2,4,4,White);
            for(int i=0;i<4;i++){
                var oldM=GUI.matrix;GUIUtility.RotateAroundPivot(i*90,new Vector2(x,y));
                float g=8+heat*109-ads*4;
                Box(x+g-1,y-1.5f,10,4,Fade(Panel,.72f));Box(x+g,y-1,8,2,White);
                if(marker>0){GUIUtility.RotateAroundPivot(45,new Vector2(x,y));Box(x+11,y-1,10,2.7f,crit?Gold:White);}
                GUI.matrix=oldM;
            }
            if(nextRound>0)Label((Round==2?"重装守卫接近":"中继站已稳定")+"   ·   "+nextRound.ToString("0.0"),x,y-136,23,White,true,true);
            if(reload>0)Label(sidearm?"转轮充能":"更换电池",x,y+55,15,White,true);
            if(super>0){
                Box(39,H-151,355,34,Panel);Box(39,H-118,355*super/StormTime,3,Violet);
                Diamond(59,H-134,10,Violet);
                Label("风暴过载   /   自动索敌",78,H-134,15,Violet,false,true);
                Label(super.ToString("0.0")+" s",334,H-134,15,White);
            }
            Box(39,H-108,355,77,Panel);Box(39,H-109,355,2,Cyan);
            Skill(79,H-70,"Q","电浆手雷",1-grenade/GrenadeCD,grenade.ToString("0.0")+" s",Cyan);
            if(super>0)Skill(253,H-70,"F","过载中",1,"",Violet);
            else Skill(253,H-70,"F","风暴过载",charge*.01f,Mathf.FloorToInt(charge)+"%",Gold);
            Color accent=sidearm?Gold:Cyan;
            Box(W-302,H-108,263,77,Panel);Box(W-302,H-109,263,2,accent);
            Label(sidearm?"C–8   /   彗星":"K–37  /  隼",W-282,H-81,17,White,false,true);
            Label(sidearm?"[ 2 ]    半自动手炮":"[ 1 ]    自动脉冲步枪",W-282,H-55,13,accent);
            Label(reload>0?"--":ammo.ToString("00"),W-116,H-75,42,ammo<=Mag/4?Gold:White,true,true);
            Label(" / "+Mag,W-87,H-67,15,White);
            Box(W-151,H-46,91*(reload>0?1-reload/ReloadTime:(float)ammo/Mag),3,accent);
            if(!started){
                Box(x-275,H-142,550,111,Panel);
                Label("单击进入战斗      ·      V 查看装甲",x,H-116,22,White,true,true);
                Label("1  步枪     ·     2  手炮     ·     滚轮切枪     ·     F  自动索敌",x,H-84,16,Gold,true);
                Label("WASD 移动   ·   左键射击   ·   右键瞄准   ·   R 换弹   ·   Esc 暂停",x,H-58,16,Cyan,true);
            }
            if(paused||(Won&&victoryDelay<=0)||Failed){
                Box(0,0,W,H,Fade(Panel,.54f));Box(x-274,y-97,548,193,Panel);Box(x-274,y-97,548,2,Won?Gold:Cyan);
                Label(paused?"战术暂停":Won?"中继站已收复":"护盾已失效",x,y-34,33,Won?Gold:White,true,true);
                Label(paused?"单击或按 Esc 继续":"击破 "+Kills+" 台敌机     ·     按 R 重新部署",x,y+23,18,White,true);
                Label("V 装甲    1 / 2 切枪    Shift 冲刺    空格 跳跃    Q 手雷    F 大招",x,y+63,15,Cyan,true);
            }
            GUI.matrix=matrix;GUI.color=old;
        }
    }
}