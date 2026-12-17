// Concentration -> absorbance. Layers are deposited in optical density rather than added grey.
float CellHash(float2 q)
{
    float3 a=frac(q.xyx*float3(.1031,.1030,.0973));
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
}
float BrokenLine(float d, float width)
{
    float aa=max(.00035,.58*fwidth(d));
    return 1-smoothstep(max(0,width-aa),width+aa,d);
}
// Mortar is offset row by row. Corner chipping is continuous across slab boundaries.
float3 Flagstones(float2 p,float4 dry,float4 cloud,float4 wash,float vertical)
{
    float2 st=p*lerp(float2(.78,1.21),float2(1.46,2.72),vertical);
    float2 irregular=Swirl(p*.091).rg-.5;
    st+=.09*irregular+.035*(dry.rg-.5)+.012*(dry.aa-.5);
    st.y+=.13*sin(st.x*.89+sin(st.y*.55)*1.13);
    float row=floor(st.y);
    st.x+=row*.433+CellHash(row+.11)*2;
    float cellWidth=lerp(.73,1.16,CellHash(row+.31));
    st.x*=cellWidth;
    st.x+=.088*sin(st.x*3.52+st.y*.63);
    float2 tile=floor(st), f=frac(st);
    float value=CellHash(tile);
    float2 margin=min(f,1-f)/float2(cellWidth,1.39);
    float groove=min(margin.x,margin.y);
    float roundCorner=length(max(.081-margin,0));
    groove=min(groove,.093-roundCorner+.024*(cloud.g-.5));
    float dams=(1-smoothstep(.001,.077,groove));
    float density=saturate(cloud.g*.71+dry.g*.66+wash.a*.43-.34);
    float seam=BrokenLine(groove,.001+.012*density*density);
    float edge=dams*density*density;
    float bevel=BrokenLine(abs(groove-.019),.008)*lerp(.0,1,density);
    float cleft=abs(f.x-.13-.72*f.y-.36*value+.083*(dry.r-.5));
    float crack=BrokenLine(cleft,.004)*(1-smoothstep(.06,.53,f.y))*smoothstep(.57,.87,value);
    // Low banks absorb water. Tops of the flags keep dry voids along chipped rims.
    float wet=smoothstep(.56,.85,cloud.g*.74+wash.r*.26+dry.a*.091);
    float lip=bevel*step(f.x+.83*f.y,.9);
    return float3(value, seam*(.3+1.21*density)+edge*.76+crack*.82+.33*wet, lip);
}
float3 HandTint(float tone)
{
    float t=saturate(tone);
    // Near-neutral Chinese ink. Warmer buff fibres emerge only as the ink thins.
    return lerp(IT_Soot,IT_Paper,t)*lerp(half3(1.017,.975,.949),half3(1,1,1),saturate(t*1.45));
}
half3 PaintedSurface(V i, float wetEdge)
{
    float3 p=i.original, n=normalize(i.normal);
    float3 toEye=_WorldSpaceCameraPos-i.world;
    float range=max(.01,length(toEye));
    float facing=abs(dot(n,toEye/range));
    float detail=1-smoothstep(7,46,range);
    float hair=1-smoothstep(3,20,range);
    float2 face=abs(n.y)>.65?p.xz:(abs(n.x)>.67?p.zy:p.xy);
    float2 local=face*max(.1,_StrokeScale);
    float resident=(_Pattern>3.5&&_Pattern<4.5&&_Authored>=0)?_TextureWeight:0;
    float tex=dot(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb,float3(.299,.587,.114));
    float tone=dot(_BaseColor.rgb,float3(.299,.587,.114));
    if(_Authored>.5)
    {
        float v=dot(i.tint.rgb,float3(.34,.47,.19));
        tone=clamp(v*.89+.017,.002,.98);
    }
    float2 st=lerp(local,i.uv*float2(1.5,3.5),_DirectionalUV);
    if(_Pattern>2.5&&_Pattern<3.5)st*=.83;
    st=lerp(st,i.uv*float2(3.7,4.5),resident);
    if(_Pattern>4.5&&_Pattern<5.5)
        st=float2(i.uv.x*53+p.y*.029,i.uv.y*2.74+p.y*.019);
    // Wide slopes, two crossing tracks and courtyards need different frequencies.
    // Draw a single changing wash across the whole basin, without an axis-aligned tile.
    float4 earth=0;
    if(_Pattern>6.5)
    {
        earth=Fibre(p.xz*.00789+float2(.71,.13));
        float2 slope=mul(float2x2(.884,.468,-.468,.884),p.xz);
        float2 warp=Swirl(slope*.01871).gr-.5;
        st=slope*.416+(earth.rg-.5)*1.51+.773*warp;
        st+=float2(sin(p.z*.132+p.x*.105),cos(p.x*.145-p.z*.117))*.824;
    }
    float4 cloud=Fibre(st*.098);
    float2 fibreUV=st*.36+float2(cloud.g,cloud.r)*.017;
    float4 dyed=Fibre(fibreUV);
    float4 grain=Fibre(st*1.08);
    float4 brush=Swirl(st*.102);
    float2 uv=abs(frac(st*float2(.061,.075))*2-1);
    float3 original=SAMPLE_TEXTURE2D(_BrushAtlas,sampler_BrushAtlas,_BrushPanel.xy+.006+uv*.488).rgb;
    float originalDensity=.5-dot(original,float3(.299,.587,.114));
    float base=clamp(tone,.002,1);
    float mass=0,white=0,mist=0;
    float water=cloud.r*.46+dyed.g*.39+brush.b*.15;
    float pigment=water*.67+grain.a*.14+cloud.g*.19;
    float sharp=smoothstep(.604,.85,dyed.b*.58+grain.b*.42);
    float dry=sharp*smoothstep(.25,.72,cloud.g)*detail;
    float broken=smoothstep(.35,.77,dyed.g*.69+.37*grain.a);
    float lightChoke=0;
    if(_Pattern<.5)
    {
        // Lime wash, ceramic and folded paper share diluted pigment but take different densities.
        float ceramic=1-smoothstep(.342,.538,tone);
        float capillary=Fibre(st*float2(.6,.056)).b;
        float h=p.y+.23*(dyed.g-.5);
        float foot=1-smoothstep(.13,.58+.95*saturate(water*.68+capillary*.32),h);
        float rain=smoothstep(.36,.87,capillary*.63+water*.42);
        float eave=exp2(-abs(h-3.15)*3.8)+exp2(-abs(h-6.54)*2.5);
        mass+=(foot*(.29+.74*rain+.59*broken)+eave*(.21+.25*rain))*_ContactInk;
        mass+=.38*max(0,pigment-.43)+.126*smoothstep(.44,.68,rain)*broken;
        mass+=ceramic*(.44*pow(1-facing,2)+.13*dyed.g);
        white+=ceramic*pow(saturate(dot(reflect(-toEye/range,n),normalize(float3(-.4,.78,-.32)))),25)*.46;
        white+=dry*.067;
    }
    else if(_Pattern<1.5)
    {
        float4 stem=Fibre(st*float2(.52,.165)+cloud.rg*.026);
        float fine=(stem.b-.5)*1.42+(dyed.b-.5)*.41;
        float split=smoothstep(.58,.91,stem.b)*smoothstep(.34,.72,dyed.g);
        base*=.83+cloud.r*.54;
        mass+=fine*.63*detail+split*1.12+smoothstep(.4,.82,cloud.g)*.46;
        mass+=(1-smoothstep(.14,.73+cloud.r*.36,p.y))*(.46+.78*water+broken*.38)*_ContactInk;
        white+=detail*(smoothstep(.68,.881,1-stem.b)*(.036+.069*broken)+dry*.067);
        white+=smoothstep(.57,.86,dyed.g)*smoothstep(.55,.81,stem.r)*.088;
        lightChoke=.17;
    }
    else if(_Pattern<2.5)
    {
        float axis=step(abs(n.z),abs(n.x));
        float2 roof=lerp(p.xz,p.zx,axis);
        roof.y+=p.y*.29;
        float2 tile=roof*float2(3.64,2.81)+.061*(dyed.rg-.5);
        float2 f=frac(tile);
        float crest=sin((tile.x-.22)*6.283);
        float seam=BrokenLine(abs(f.x-.185),.065);
        float lip=BrokenLine(abs(f.y-.096),.06);
        float overlap=1-smoothstep(.12,.36,f.y);
        float rolled=BrokenLine(abs(f.x-.27),.059);
        base*=.53+.81*CellHash(floor(tile));
        mass+=detail*(.71*overlap+.62*seam+.55*crest)+.52*water;
        white+=((rolled*.092+lip*.056)*(.24+.76*broken)+dry*.076)*detail;
        white+=.081*smoothstep(.58,.83,brush.b)*smoothstep(.52,.86,cloud.r);
        lightChoke=.25;
    }
    else if(_Pattern<3.5)
    {
        float vertical=1-smoothstep(.32,.81,abs(n.y));
        float3 slab=Flagstones(face,dyed,cloud,grain,vertical);
        base=lerp(.436,.813,slab.x)*lerp(1,.66,vertical);
        base*=lerp(.755,1.105,saturate(tone*1.68));
        float brokenWet=pow(saturate(.97-cloud.g*.8+.44*dyed.r),2);
        mass=slab.y*lerp(.167,.91,detail)+.34*(water-.43)+(.33*grain.g-.16)*detail;
        mass+=brokenWet*.63*(1-smoothstep(-1.3,-.54,p.y));
        white+=slab.z*.22*detail+dry*.07;
        mass+=.23*max(0,.56-brush.a)*broken;
    }
    else if(_Pattern<4.5)
    {
        if(_TextureWeight>.1)
        {
            // Preserve painted faces and seams. Hatch only across the folds, in the rig's own UVs.
            float trace=length(float2(ddx(tex),ddy(tex)));
            float fabric=pow(saturate(tex),.76);
            base=lerp(base,.014+.843*fabric,_TextureWeight);
            float crease=pow(1-facing,3);
            mass+=.41*(dyed.r-.39)+crease*.86+broken*.095-.065;
            mass+=saturate(trace*2.7)*.54*detail;
            white+=dry*.058;
        }
        else
        {
            float fold=Fibre(float2(st.x*.224,st.y*.057)).b;
            base*=.58+.68*fold;
            float2 petal=frac(i.uv*float2(4,5)+.036*dyed.rg)-.5;
            float a=atan2(petal.x,petal.y+.00001);
            float stem=BrokenLine(abs(petal.x-.19*sin(petal.y*5)),.012);
            float flower=BrokenLine(abs(length(petal)-.15-.06*cos(5*a)),.023);
            mass+=.5*(fold-.36)+.62*broken*detail*(flower+stem);
            mass+=(1-smoothstep(.04,.42,i.uv.y))*water*.51;
            white+=pow(saturate(grain.a),3)*.13*hair;
        }
    }
    else if(_Pattern<5.5)
    {
        float slope=1-saturate(abs(n.y));
        float2 ridgeUV=float2(i.uv.x*12.0-p.y*.0037,i.uv.y*.49+p.y*.0048);
        ridgeUV.x+=sin(p.y*.113+p.z*.062)*.021+cloud.r*.04;
        ridgeUV.y+=.05*dyed.g+.013*sin(87*i.uv.x);
        float4 rock=Fibre(ridgeUV+.024*(brush.rg-.5));
        float4 stroke=Fibre(ridgeUV*float2(1.56,.87)+.034*(rock.rg-.5));
        float wash=rock.r*.23+brush.b*.33+stroke.g*.25+rock.b*.19;
        float inclusion=smoothstep(.53,.79,wash);
        float4 runs=Swirl(ridgeUV*float2(2.03,.874)+rock.gb*.08);
        float veins=smoothstep(.45,.83,stroke.b)*smoothstep(.28,.75,rock.g)*runs.b;
        float weather=saturate(.23+water*.45+inclusion*.61+veins*.46);
        float lightFace=saturate(dot(n,normalize(float3(-.53,.61,-.29))));
        float shape=.48+weather*.96+(.42-lightFace)*.48;
        float altitude=p.y+9*(cloud.g-.5);
        float stratus=exp2(-abs(altitude-9-12*rock.r)*.157);
        float valley=1-smoothstep(4,30+14*cloud.r,altitude);
        float rim=1-smoothstep(.02,.24,facing);
        if(_MountainWorldSpace<.5)valley=1-smoothstep(.04,.62,i.uv.y+.19*(rock.g-.5));
        mist=saturate(valley*.81+stratus*.57+cloud.g*.21);
        base=lerp(1,base,saturate(shape));
        float dots=smoothstep(.64,.8,runs.b*.38+grain.g*.56+stroke.g*.19);
        float cliff=smoothstep(.26,.81,slope)*smoothstep(.27,.76,dyed.g);
        mass+=dots*cliff*.67+.215*inclusion;
        mass-=.33*(1-cliff)*cloud.g;
        mass+=((slope*.36+.24)*inclusion+veins*.54+rim*.21+smoothstep(.58,.91,stroke.g)*.19)*shape;
        white+=.12*smoothstep(.7,.85,stroke.b);
    }
    else if(_Pattern<6.5)
    {
        float textureValue=lerp(1,.45+.97*tex,_TextureWeight);
        base*=textureValue*(.54+.97*brush.r);
        mass+=.76*(water-.39)+.45*broken;
        white+=.35*dry+.074*smoothstep(.58,.83,grain.a);
        if(_Authored>.5)base=lerp(base,tone,smoothstep(.32,.72,tone));
        lightChoke=.36;
    }
    else
    {
        float verge=smoothstep(47,84,abs(p.x)+5*earth.g);
        float chalk=earth.r*.54+earth.g*.27+cloud.r*.19;
        float weather=smoothstep(.44,.69,chalk*.47+water*.217+dyed.r*.237+grain.r*.076);
        float track=abs(abs(p.x)-58+sin(.151*p.z+1.8)*1.39+sin(.32*p.z)*.624);
        float strip=1-smoothstep(.89,3.6,track+1.73*(pigment-.5));
        strip*=1-smoothstep(46,67,abs(p.z));
        float path=strip*(1-smoothstep(.517,.831,water));
        float3 slab=Flagstones(float2(p.z*.84,p.x*.876),dyed,cloud,grain,.0);
        float pool=smoothstep(.621,.696,pigment*.529+chalk*.262+dyed.r*.209);
        base=lerp(.656,.48,verge)*(.814+.29*earth.g+.17*cloud.g);
        base=lerp(base,.43+.32*slab.x,path);
        mass+=weather*(.297+.431*verge)+.136*broken+.161*pool;
        mass+=path*(slab.y*lerp(.23,.74,detail)-.16);
        mass+=.409*verge*(cloud.g-.235);
        white+=dry*.12+slab.z*.16*path*detail+pool*(1-facing)*.157;
        lightChoke=.16;
    }
    float mountain=(_Pattern>4.5&&_Pattern<5.5)?1:0;
    if(_Authored>.5)
    {
        // The book carries tone and finish per loop. Keep calligraphy dark even on pale silk.
        white*=smoothstep(.036,.21,tone);
        if(_Pattern<1.5)
        {
            float washPaper=smoothstep(.18,.53,tone);
            mass*=lerp(1,.41,washPaper);
            base=lerp(base,tone,washPaper);
        }
    }
    float lightDir=saturate(.43+.57*dot(n,normalize(float3(-.42,.83,-.39))));
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    float ao=1;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        if(_InkReflectionPass<.5)
            ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion;
    #endif
    float shade=(1-smoothstep(.1,.89,lightDir))*.42+(1-sun.shadowAttenuation)*.58+(1-ao)*1.6;
    if(_IT_ContactWeight>.01 && resident<.01 && p.y<2.6 && abs(n.y)>.29)
    {
        float2 contactUV=(p.xz-float2(0,9)+float2(.041,.064)*(grain.ga-.5))/192+.5;
        float contact=SAMPLE_TEXTURE2D(_IT_ContactMap,sampler_IT_ContactMap,contactUV).r;
        float height=(_Pattern>2.5&&_Pattern<3.5)?1:1-smoothstep(.08,.73,p.y);
        float tint=contact*(.93+.32*water+.18*broken)*height*saturate(.6+n.y*.7);
        mass+=tint*1.26;
        white*=1-.71*tint;
    }
    mass+=shade*(1-.9*mountain)*(.95-lightChoke);
    mass+=(.47-water)*(-.43-_Wash*.56);
    if(_Pattern<6.5)mass+=originalDensity*_BrushWeight*(.32+.43*detail);
    float silhouette=pow(1-facing,4);
    float sharpEdge=length(ddx(n))+length(ddy(n));
    float contour=(silhouette*(.45+1.22*broken)+min(1,sharpEdge)*.73)*_Outline;
    mass+=contour*(.22+1.35*detail);
    float soak=RakeWash(p);
    float pull=Withdrawal(p,water);
    mass+=soak*(1.24+1.42*broken);
    mass+=wetEdge*(1.4+broken*.96);
    white*=1-saturate(wetEdge+soak);
    float reflectance=base*exp2(-mass*1.47);
    reflectance=lerp(saturate(reflectance),1,saturate(white));
    reflectance*=1+(.054+hair*.086)*(grain.a-.5);
    // Reflectance, not HDR emission. Exposed fibres catch a little of the surrounding wash.
    float3 color=HandTint(reflectance);
    if(_Authored>.5)
    {
        color*=lerp(half3(1,1,1),saturate(i.tint.rgb/max(.026,tone)*.69+.35),.26);
        if(_Authored>1.5 && _Authored<2.5) color+=tone*half3(.193,.13,.057);
    }
    if(wetEdge>.038)
    {
        float2 drag=Swirl(st*.47+float2(.013,-.041)*_Time.y).rg-.5;
        float3 bevel=normalize(n+float3(drag.x,.29,drag.y)*.34);
        float3 bounce=reflect(-toEye/range,bevel);
        float sky=smoothstep(.33,.94,bounce.y);
        float spec=pow(saturate(dot(bounce,normalize(float3(-.23,.83,.417)))),21);
        float crescent=smoothstep(.35,.81,wetEdge)*(1-smoothstep(.83,.997,wetEdge));
        color+=float3(.783,.862,.886)*crescent*(.048*sky+.24*spec+.085*silhouette);
    }
    if(_IT_Seep.w>.5 && abs(n.y)>.49 && ((_Pattern>2.5 && _Pattern<3.5)||_Pattern>6.5))
    {
        float2 stA=(p.xz-_IT_Seep.xy)*_IT_Seep.z+.5;
        float2 lipRange=min(stA,1-stA);
        float inside=smoothstep(.001,.119,min(lipRange.x,lipRange.y));
        float3 wet=SAMPLE_TEXTURE2D(_IT_SeepMap,sampler_IT_SeepMap,stA).rgb*inside;
        float dilute=wet.r*(.599+.413*dyed.g+.31*grain.r);
        color=lerp(color,IT_Soot,1-exp2(-5.14*dilute));
        float skim=pow(1-facing,4)*.131;
        float2 slope=(grain.ga-.5)*.156+(dyed.rg-.5)*.26;
        float3 normalWet=normalize(n+float3(slope.x,.0,slope.y));
        float3 reflected=reflect(-toEye/range,normalWet);
        float rim=pow(saturate(dot(reflected,normalize(float3(-.33,.56,.68)))),29);
        color+=half3(.854,.908,1)*(.009+skim+rim*.38)*wet.g+.29*wet.b;
    }
    float depth=smoothstep(7,max(30,.87*_FadeNear),range);
    float farFog=smoothstep(_FadeNear*.84,max(_FadeNear+1,_FadeFar*.93),range);
    float air=1-(1-.253*depth)*(1-farFog);
    if(mountain>.5)air=lerp(.113,.795,smoothstep(_FadeNear*.81,_FadeFar*1.13,range));
    float3 paper=IT_Paper*(.987+.049*(cloud.g-.5));
    color=lerp(color,paper,saturate(1-(1-air)*(1-mist)));
    // Only the pigment lifts. Preserve form, ink shadows and the faces of the witnesses.
    color=lerp(color,paper,pull*lerp(.326,.134,resident)*(.72+.39*dyed.g));
    float goodbye=FarewellWash(p,_Pattern,resident,cloud.r,dyed.g);
    return lerp(color,IT_Paper,goodbye);
}
