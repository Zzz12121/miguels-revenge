Shader "Project/FinalChapter/Weathered"
{
    Properties
    {
        [NoScaleOffset] _Masonry("Weathering", 2D)="gray"{}
        [NoScaleOffset] _Joints("Slate joints", 2D)="gray"{}
        [NoScaleOffset] _Lumber("Growth rings", 2D)="gray"{}
        [Enum(Craft,0,Foothill,3,Cliff,6,Rope,7,Landing,8,Gravel,9,Mist,10,Bark,11)] _Kind ("Surface", Float)=0
        _Tint("Pigment",Color)=(1,1,1,1)
        _Sun("Haze", Color)=(.86,.84,.78,1)
        _Far("Distance", Float)=0
        _Across("Deck runs east", Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint,_Sun;
            float _Kind,_Far,_Across;
        CBUFFER_END
        TEXTURE2D(_Joints); SAMPLER(sampler_Joints);
        TEXTURE2D(_Masonry); SAMPLER(sampler_Masonry);
        TEXTURE2D(_Lumber);
        struct Input {
            float4 p:POSITION; float3 normal:NORMAL; half4 tint:COLOR;float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Pixel {
            float4 p:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;
            half4 colour:TEXCOORD2;float2 uv:TEXCOORD3;
        };
        float3 position(Input v)
        {
            float3 p=TransformObjectToWorld(v.p.xyz);
            if (_Kind<-1.5)
            {
                // Top seam is lashed to the hand rope. Waves propagate down to the fringe.
                float t=smoothstep(.052,.71,-v.p.y);
                float phase=1.67*p.z-4.75*_Time.y-6.92*v.p.y;
                float breath=.57+.33*sin(phase)+.17*sin(phase*2.31+.87*_Time.y);
                p.xz+=float2(.204,-.068)*breath*t;
                p.y+=.087*t*t*breath*breath;
            }
            else if (_Kind<-.5)
            {
                // Indigo cloth is stitched along its upper edge. The embroidered crests
                // share the same displacement as the folds beneath them.
                float t=saturate(-v.p.y);
                float breeze=sin(2.132*p.x+1.93*_Time.y)+.41*cos(p.z+3.27*_Time.y);
                p.xz+=float2(.014,-.062)*t*t*breeze;
                p.y+=.019*t*t*breeze*breeze;
            }
            if (_Kind>=-1.5 && _Kind<.5 && v.tint.a>.87)
            {
                float2 phase=p.xz*float2(.784,.618)+_Time.y*float2(1.22,1.76);
                p.xz+=min(.087,.015*abs(v.p.y))*(sin(phase+cos(phase.yx))+.29*sin(phase.yx*3.44+p.y));
            }
            return p;
        }
        Pixel vert(Input i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            Pixel o;
            o.world=position(i);
            o.normal=TransformObjectToWorldNormal(i.normal);
            o.p=TransformWorldToHClip(o.world);
            o.colour=i.tint;
            o.uv=i.uv;
            return o;
        }
        half4 depthNormal(Pixel i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
        {
            half3 n=normalize(i.normal)*IS_FRONT_VFACE(front,1,-1);
            #if defined(_GBUFFER_NORMALS_OCT)
            float2 oct=PackNormalOctQuadEncode(n);
            return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
            #else
            return half4(n,0);
            #endif
        }
        half4 blank(Pixel i):SV_Target{return 0;}
        half4 rock(float2 uv){return SAMPLE_TEXTURE2D(_Masonry,sampler_Masonry,uv);}
        half4 wood(float2 uv){return SAMPLE_TEXTURE2D(_Lumber,sampler_Masonry,uv);}
        float noiseCell(float2 cell)
        {
            float3 p=frac(cell.xyx*float3(.1031,.11369,.13787));
            p+=dot(p,p.yzx+19.19);
            return frac((p.x+p.y)*p.z);
        }
        half3 paving(float2 p,half4 grain,half4 grit,float dist,inout half3 n)
        {
            // Staggered ashlar, crumbled joints, washed spots and thin brass setting-out marks.
            float2 cell=p/float2(1.45,.864);
            cell.x+=floor(cell.y)*.5;
            float d=noiseCell(floor(cell));
            float2 uv=frac(cell);
            float2 edge=(.5-abs(uv-.5))*float2(1.45,.864);
            float radius=min(edge.x,edge.y)+.006*(grain.b-.53)+.013*(grit.a-.54);
            float aa=max(.002,.53*length(fwidth(p)));
            half joint=smoothstep(.009-aa,.013+aa,radius);
            half bevel=smoothstep(.011-aa,.046+aa,radius);
            float2 dir=sign(.5-uv)*float2(step(edge.x,edge.y),step(edge.y,edge.x));
            n.xz-=dir*.44*joint*(1-bevel);
            half3 stone=lerp(half3(.172,.183,.194),half3(.31,.293,.251),d)*(.58+.54*grain.b+.364*grit.a);
            stone*=.70+.3*bevel;
            stone=lerp(half3(.059,.054,.049),stone,joint);
            return stone;
        }
        // The visible rock and the mist floor use the same view ray. Sampling
        // elevated sheets at different depths gives the valley motion parallax
        // without introducing another alpha layer over the existing cliff fog.
        half3 vapour(float3 view,float3 origin)
        {
            float2 ray=view.xz/max(.045,-view.y);
            float t=_Time.y;
            float2 lower=origin.xz+ray*(origin.y+31)+float2(.28,-.331)*t;
            float2 high=origin.xz+ray*(origin.y+16)+float2(-.414,.239)*t;
            half4 shape=rock(lower*.0071);
            half4 billow=rock(high*float2(.013,.0086)+shape.rg*.052);
            half4 wisp=rock(high*.031+float2(.074,.03)*billow.rg+t*.00093);
            float cloud=saturate(.52+(shape.b-.49)*1.1+(billow.b-.517)*.825+(wisp.a-.55)*.32);
            float glint=saturate(.45+.86*(billow.r-.5)+.45*(wisp.g-.5));
            half3 basin=lerp(half3(.183,.263,.301),half3(.527,.601,.604),cloud);
            basin+=half3(.178,.144,.088)*glint*smoothstep(.46,.84,cloud);
            return lerp(_Sun.rgb,basin,smoothstep(.037,.349,-view.y)*.83);
        }
        half4 colour(Pixel i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
        {
            float3 p=i.world;
            float3 viewer=GetCameraPositionWS();
            float d=distance(viewer,p);
            if(_Kind>9.5&&_Kind<10.5)return half4(vapour((p-viewer)/max(.001,d),viewer),1);
            half3 n=normalize(i.normal)*IS_FRONT_VFACE(front,1,-1);
            half3 n0=n;
            float2 surf=abs(n.y)>.65?p.xz:float2(abs(n.x)>.64?p.z:p.x,p.y);
            half4 fine=rock(surf*.609);
            half4 broad=rock(surf*.124+float2(.32,.67));
            half4 var=rock(p.xz*.019+p.y*.015);
            half3 albedo=_Tint.rgb;
            half shine=.023;
            half emission=0;
            half trans=0;
            half3 specular=half3(1,.88,.718);
            float2 delta=(fine.rg-.5)*.46+(broad.rg-.5)*.202;
            if(_Kind<.5)
            {
                half kind=i.colour.a;
                albedo*=i.colour.rgb;
                if(kind>.087 && kind<.15)
                {
                    float2 uv=i.uv*float2(.79,.41)+surf*.057;
                    half4 grain=wood(uv);
                    delta=(grain.rg-.5)*.292;
                    albedo*=.46+.43*grain.a+.59*grain.b+.128*broad.b;
                    shine=.052;
                }
                else
                {
                    albedo*=.77+.27*fine.b+.24*broad.b;
                    shine=kind>.38 && kind<.68?.34:.03;
                    trans=step(.875,kind);
                    emission=step(.701,kind)*step(kind,.75)*.772;
                    if(kind>.805)delta*=.146;
                }
                albedo*=lerp(.68,1,saturate(abs(p.y)*1.4));
            }
            else if(_Kind<3.5)
            {
                // Loose gravel fans out to grass along the approach. No mesh covers the door threshold.
                float path=abs(p.x+1.72*sin(.072*p.z)*saturate(-p.z*.08));
                half border=smoothstep(3.31,6.92,path+(broad.b-.5)*1.58);
                half3 soil=lerp(half3(.17,.107,.057),half3(.315,.276,.207),broad.b);
                half3 cover=lerp(half3(.067,.094,.037),half3(.296,.273,.118),saturate(var.b*1.62+broad.a*.47-.42));
                albedo*=lerp(soil,cover,border)*(.38+fine.b*.91+.378*broad.a);
                if(path<5.1 && p.z>-37.8 && p.z<8.1)
                {
                    float2 a=p.xz;a.x+=1.72*sin(.072*p.z)*saturate(-p.z*.08);
                    half way=(1-smoothstep(3.16,4.34,path+fine.b*.44)) * smoothstep(-37.,-27.,p.z+broad.a*1.75);
                    albedo=lerp(albedo,paving(a,fine,broad,d,n),way);
                }
                albedo*=.89+.24*var.a;
            }
            else if(_Kind<6.5)
            {
                // The island shafts are connected bedrock. Project the broad striations across
                // mesh boundaries, keep vertical erosion at a separate frequency from the ledges.
                float2 s=float2((p.x+p.z*.68)*.039,p.y*.011);
                half4 coarse=rock(s+broad.b*.007);
                half4 crack=rock(s*float2(3.325,1.87)+coarse.a*.017);
                half4 bed=rock(float2((p.x-p.z*.12)*.019,p.y*.142+p.x*.012)+coarse.ba*.036);
                float lichen=smoothstep(.38,.88,n0.y+.28*(var.b-.35)+.38*(broad.a-.57));
                half3 t=lerp(half3(.059,.076,.089),half3(.238,.222,.19),coarse.b);
                t*=.475+.35*crack.b+.643*bed.b+.128*fine.a;
                albedo*=lerp(t,half3(.071,.11,.044)*(.48+crack.b),lichen);
                float2 ledge=surf*float2(.224,.238)+float2(.037*surf.y,-.031*surf.x);
                half4 joint=SAMPLE_TEXTURE2D(_Joints,sampler_Joints,ledge+broad.rg*.011);
                float veil=1-smoothstep(17.,36.,d);
                half raised=saturate(.53*joint.b+.47*joint.a);
                half split=smoothstep(.089,.393,raised);
                half dry=smoothstep(.324,.937,raised);
                albedo*=lerp(1.,.32+split*(.586+.736*dry),veil);
                albedo+=half3(.048,.052,.049)*dry*veil;
                float wet=smoothstep(.447,.678,lichen+.36*crack.a);
                albedo=lerp(albedo,albedo*half3(.724,1.083,.449),wet*veil);
                delta+=(joint.rg-.5)*1.533*veil+(crack.rg-.5)*.68+(bed.rg-.5)*.43;
                shine=.045;
                emission=veil*(.018+.057*max(0.,n.y+.5));
            }
            else if(_Kind<7.5)
            {
                // Cylindrical ropes both along the deck and vertically at its drops.
                float2 uv=i.uv;
                half4 braid=wood(uv*float2(.18,.27)+surf*.081);
                float phase=uv.x*3.0-(lerp(p.z,p.x,_Across)+p.y)*16.5;
                float resolve=1-smoothstep(.17,.64,fwidth(phase));
                float2 twist=float2(cos(phase*6.283),sin(phase*6.283))*resolve;
                albedo*=(.523+.78*braid.a+.25*braid.b)*(.89+.33*twist.x);
                delta=(braid.rg-.5)*.53+twist.y*float2(.31,.2);
            }
            else if(_Kind<8.5)
            {
                float2 deck=lerp(p.zx,float2(p.x,p.z-200),_Across);
                half4 grain=wood(deck*float2(.67,.198));
                float board=floor(deck.x/.42+.5);
                float seed=noiseCell(board.xx);
                float2 grainUV=deck*float2(2.74,.382)+float2(seed,.32*seed);
                half4 split=wood(grainUV);
                half tread=(1-smoothstep(.28,.95,abs(deck.y)))*smoothstep(.1,.77,split.b+.34*grain.a);
                half wet=smoothstep(.32,.63,broad.a*.71+grain.b*.36-.13*tread);
                albedo*=lerp(.698,1.046,seed)*(.224+.61*grain.b+.56*grain.a+.32*broad.a);
                albedo=lerp(albedo,half3(.26,.193,.137),tread*.43);
                albedo*=(.764+.43*split.a)*lerp(1,.766,wet);
                delta=(grain.rg-.5)*.461+(split.rg-.5)*.288;
                shine=.048+.142*wet;
            }
            else if(_Kind>10.5)
            {
                // Bark follows the trunk's native longitudinal UVs. Lichen is a
                // second world-space wash, stronger on up-facing roots and forks.
                float2 cambium=i.uv*float2(1.19,.413);
                cambium.x+=(broad.a-.5)*.038;
                half4 rings=wood(cambium);
                half4 grooves=wood(cambium*float2(3.84,1.65)+.248);
                half ridge=saturate(.55+(rings.b-.48)*1.86+(grooves.a-.5)*.65);
                half fissure=smoothstep(.1,.44,ridge);
                half lichen=smoothstep(.55,.89,broad.b*.681+fine.a*.32+n0.y*.31+var.a*.17);
                albedo*=lerp(.276,1.264,ridge)*(.65+.51*fissure)*(.74+.46*broad.a);
                albedo=lerp(albedo,half3(.091,.126,.057)*(.57+fine.a),lichen*.89);
                delta=(rings.rg-.5)*.607+(grooves.rg-.5)*.366;
                shine=.018;
                emission=.041;
            }
            else
            {
                float walk=abs(p.x-.46*sin(p.z*.65));
                half worn=1-smoothstep(1.21,3.46,walk+broad.a*.776+fine.b*.261);
                half4 chalk=rock(p.xz*2.411);
                half frost=saturate(.61+1.17*(broad.b-.5)+.471*(var.a-.51));
                half3 pebbles=lerp(half3(.124,.102,.079),half3(.329,.28,.213),frost);
                half3 grass=lerp(half3(.045,.062,.019),half3(.137,.153,.039),frost);
                half lawn=lerp(1,saturate(.38+.62*broad.a+chalk.a*.511),worn);
                albedo*=lerp(grass,pebbles,worn*lawn);
                albedo*=.245+.64*chalk.b+.42*fine.a+.39*fine.b+.146*broad.b;
                // Low raking shade beneath the pairs of inset stones.
                float z=round((p.z-7)*.5)*2+7;
                float rr=length(float2(p.x-.58*sin((z-6)*.65),p.z-z)*float2(.76,1.29));
                albedo*=.65+.35*smoothstep(.48,.998,rr+.145*(fine.b-.5));
                delta+=(chalk.rg-.5)*.53;
                shine=.011;
            }
            float3 bump=abs(n0.y)>.65?float3(delta.x,0,delta.y):
                         (abs(n0.x)>.64?float3(0,delta.y,delta.x):float3(delta.xy,0));
            n=normalize(n+bump*.77);
            float3 eye=SafeNormalize(GetCameraPositionWS()-p);
            Light sun=GetMainLight(TransformWorldToShadowCoord(p));
            half lit=saturate(dot(n,sun.direction));
            half3 bounce=max(SampleSH(n0),half3(.115,.128,.16));
            half shadow=lerp(.154,1,sun.shadowAttenuation);
            half3 light=sun.color*shadow;
            half ndh=saturate(dot(n,SafeNormalize(sun.direction+eye)));
            half3 col=albedo*(bounce*.782+light*(lit*.76+.148));
            col+=specular*light*pow(max(.0001,ndh),27)*shine*lit;
            col+=albedo*(emission+trans*pow(saturate(-dot(eye,sun.direction)),3)*.57);
            half k=saturate(_Far*d);
            col=lerp(col,_Sun.rgb,k*(.29+.68*k));
            col=MixFog(col,ComputeFogFactor(TransformWorldToHClip(p).z));
            if (_Kind>5.5 && _Kind<6.5 && _Far==0 && p.y<1)
            {
                half density=1-smoothstep(-32.,-4.,p.y+8.51*(var.b-.54)+2.76*(broad.a-.47));
                col=lerp(col,vapour(-eye,viewer),density);
            }
            return half4(col,1);
        }
        ENDHLSL

        Pass
        {
            Name "Weathering"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment colour
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment blank
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depthNormal
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadeVert
            #pragma fragment blank
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            Pixel shadeVert(Input i)
            {
                Pixel o=vert(i);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 dir=normalize(_LightPosition-o.world);
                #else
                    float3 dir=_LightDirection;
                #endif
                o.p=TransformWorldToHClip(ApplyShadowBias(o.world,o.normal,dir));
                o.p=ApplyShadowClamping(o.p);
                return o;
            }
            ENDHLSL
        }
    }
}
