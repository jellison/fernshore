shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
#include "res://World/Outcrop.gdshaderinc"
uniform bool coastal=false;
global uniform vec3 evening;
// PROTOTYPE, see PeaksDemo.cs.
uniform bool mountain=false;
uniform float tree_line=165.;
uniform float snow_line=225.;
// Look E2. Grass is the ground at every height, and rock comes through in patches.
uniform bool grassy=false;
// Shows what each spot counts as: green grass, red bare ground, blue snow, black too steep.
uniform bool census=false;
varying vec3 place;
varying vec3 slope;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    slope=NORMAL;
}
// A pattern on a wall, measured along and up it, because a face is far too
// steep for the ground map to follow. The two sides blend around a corner.
// Elsewhere one side is enough. The caller passes how far the place moves from
// pixel to pixel, because a texture read in a branch cannot tell.
vec3 wall(vec3 p,vec3 px,vec3 py,float across,mat2 size,float from,float level_share){
    vec3 c=vec3(0.);
    if(across<1.)c=textureGrad(strata,size*p.xy+from,size*px.xy,size*py.xy).rgb*(1.-across);
    if(across>0.)c+=textureGrad(strata,size*p.zy+from+.37,size*px.zy,size*py.zy).rgb*across;
    // PROTOTYPE. Mountain rock also lies nearly level, where a side view would smear it.
    if(level_share>0.)c=mix(c,textureGrad(strata,size*p.xz+from+.61,size*px.xz,size*py.xz).rgb,level_share);
    return c;
}
float chance(vec3 p){
    p=fract(p*.1031);
    p+=dot(p,p.zyx+31.32);
    return fract((p.x+p.y)*p.z);
}
// Smooth lumps, about a unit across. Returns the slope and then the height.
vec4 lumps(vec3 p){
    vec3 i=floor(p),f=fract(p);
    vec3 u=f*f*f*(f*(f*6.-15.)+10.),d=30.*f*f*(f*(f-2.)+1.);
    float a=chance(i),b=chance(i+vec3(1,0,0)),c=chance(i+vec3(0,1,0)),e=chance(i+vec3(1,1,0));
    float g=chance(i+vec3(0,0,1)),h=chance(i+vec3(1,0,1)),k=chance(i+vec3(0,1,1)),l=chance(i+vec3(1));
    vec4 x=mix(vec4(a,c,g,k),vec4(b,e,h,l),u.x);
    vec4 dx=vec4(b-a,e-c,h-g,l-k);
    vec2 y=mix(x.xz,x.yw,u.y),dy=x.yw-x.xz,xy=mix(dx.xz,dx.yw,u.y);
    return vec4(d*vec3(mix(xy.x,xy.y,u.z),mix(dy.x,dy.y,u.z),y.y-y.x),mix(y.x,y.y,u.z));
}
// Turned well away from level, so that no row of lumps lines up along a wall.
const mat3 askew=mat3(vec3(.36,.48,-.8),vec3(-.8,.6,0.),vec3(.48,.64,.6));
// Weathered rock in the colors of Rock.gdshader. It swells, breaks and pits at
// several scales. Nothing in it may repeat in rows or line up along the wall.
vec3 bedrock(vec3 p,vec3 px,vec3 py,vec3 n,float sun,float bend,float level_share){
    float across=smoothstep(-.22,.22,abs(n.x)-abs(n.z));
    vec3 huge=wall(p,px,py,across,mat2(vec2(.039,.021),vec2(-.021,.039)),.17,level_share);
    vec3 broad=wall(p,px,py,across,mat2(vec2(.104,-.078),vec2(.078,.104)),.31,level_share);
    vec3 patchy=wall(p,px,py,across,mat2(vec2(.27,.31),vec2(-.31,.27)),.53,level_share);
    // The flakes are drawn long in the texture. Turn and squeeze them, so that
    // they come out even and never read as layers.
    vec3 grain=wall(p,px,py,across,mat2(vec2(.40,.15),vec2(-.34,.17)),.71,level_share);

    // Light the wall as if it really had this relief.
    vec3 q=askew*p;
    vec4 swell=lumps(q*.52),knob=lumps(askew*q*1.25+7.),chip=vec4(0.,0.,0.,.5);
    // The chips are smaller than a pixel from afar.
    float fine=1.-smoothstep(.08,.14,max(length(px),length(py)));
    if(fine>0.)chip=mix(chip,lumps(q.zxy*3.1+3.),fine);
    vec3 rough=(swell.xyz*.62)*askew+(knob.xyz*.55)*(askew*askew)+(chip.yzx*.27)*askew;
    vec3 tilt=normalize(n-(rough-n*dot(rough,n))*.75);
    float height=.55*swell.w+.30*knob.w+.15*chip.w;

    vec3 c=mix(vec3(.64,.60,.535),vec3(.75,.635,.485),smoothstep(.36,.60,huge.r+.35*(broad.r-.5)));
    c*=.90+.32*(broad.r-.42)+.24*(patchy.r-.5)+.20*(grain.g-.5)+.10*(grain.b-.5);
    float iron=smoothstep(.50,.66,broad.r*.6+.4*patchy.r);
    c=mix(c,c*vec3(1.08,.87,.67),iron*.45);
    // Hollows and a few pits hold shade.
    c*=.80+.24*smoothstep(.30,.56,height);
    c*=1.-.22*(1.-smoothstep(.16,.30,chip.w))*smoothstep(.42,.60,patchy.r);

    float colony=smoothstep(.52,.62,huge.b*.2+.8*patchy.r);
    float crust=smoothstep(.62,.68,.6*grain.g+.4*height+.06*bend)*colony;
    c=mix(c,vec3(.74,.75,.64)*(.88+.26*grain.g),crust*.65);
    // Moss creeps over the rim, down the gentler parts and into the hollows.
    float moss=smoothstep(.62,.74,broad.r*.55+.35*patchy.r+.30*tilt.y+.28*bend-.12*(height-.5)-.06);
    c=mix(c,vec3(.35,.42,.19)*(.62+.6*grain.g),moss*.66);
    // Soil and damp gather along the foot.
    c*=mix(vec3(1.),vec3(.46,.49,.49),smoothstep(.12,.60,-bend+.30*(patchy.g-.4)));

    // Half in flat steps, like the painted rocks, and half in soft shade.
    float lit=dot(tilt,vec3(-.572,.764,-.296));
    c*=mix(planes(tilt),.58+.56*smoothstep(-.5,.95,lit),.6)*(.90+.24*dot(tilt,vec3(-.66,.36,-.66)));
    return mix(c*vec3(.74,.86,.98)+vec3(.012,.022,.046),c*vec3(1.30,1.13,.92)+vec3(.035,.018,.0),sun);
}
// Mountain rock seen from the side. Beds and blocks, lit as if each had its own tilt.
vec3 cliff(vec3 stone,vec3 p,vec3 n,float dot_size,vec3 broad,vec3 grain){
    float s=abs(n.x)>abs(n.z)?p.z:p.x;
    vec2 q=vec2(s,p.y+.05*p.x+.032*p.z+2.2*(broad.r-.5)+.5*(grain.g-.5));
    float gray=dot(stone,vec3(.34,.42,.24));
    vec3 c=mix(stone,vec3(gray),.35)*.42+vec3(.40,.375,.335)*.80;
    c*=stratum(seam(p));
    float great=1.-smoothstep(.30,1.1,dot_size),small=1.-smoothstep(.09,.30,dot_size);
    // Layered rock. Beds a few metres thick, long and wandering, with thin seams that
    // come and go. A few joints break them. Nothing closes into a net.
    vec3 soft=textureLod(strata,vec2(p.x+p.z,p.y)*.011,3.5).rgb;
    vec2 bent=vec2(s,p.y+.05*p.x+.032*p.z+4.*(soft.r-.5)+1.1*(textureLod(strata,vec2(s,p.y)*.034,3.).g-.5));
    if(great>0.){
        // Broad planes, each catching the light in its own way, without outlines.
        vec3 g=pieces(vec2(bent.x+.5*bent.y,bent.y)*vec2(.065,.19));
        vec3 tilt=normalize(n+.70*(vec3(g.y,g.z,fract(g.y*7.3))-.5)*vec3(1.,.9,1.));
        vec3 made=c*mix(1.,planes(tilt)/max(planes(n),.5),.42*smoothstep(.0,.22,g.x));
        float b=bent.y/4.6,row=floor(b),f=b-row,along=textureLod(strata,vec2(bent.x*.012,row*.37),2.).r;
        float strong=smoothstep(.36,.54,along);
        made*=.90+.20*dice(vec2(row,3.));
        // The lip of a harder bed is lit, and there is shade beneath it.
        made*=1.-.42*strong*smoothstep(.72,.95,f)*(1.-smoothstep(.965,.995,f));
        made*=1.+.17*strong*(1.-smoothstep(.0,.13,f));
        c=mix(c,made,great);
    }
    if(small>0.){
        float b=bent.y/1.25+.35*(broad.g-.5),row=floor(b),f=b-row;
        float along=textureLod(strata,vec2(bent.x*.031+row*.61,row*.23),1.5).g;
        float shown=smoothstep(.50,.62,along),wide=.035+.6*dot_size;
        vec3 made=c*(.95+.10*dice(vec2(row,11.)));
        made*=1.-.34*shown*(1.-smoothstep(wide*.4,wide,min(f,1.-f)));
        // One leaning joint in a dozen metres or so, through a bed or two.
        float tall=floor(bent.y/3.1),j=(bent.x+.35*bent.y)/11.+dice(vec2(tall,5.)),post=floor(j);
        float there=step(.70,dice(vec2(post,tall)+7.)),across=abs(j-post-.5-.5*(dice(vec2(tall,post))-.5))*11.;
        float ends=smoothstep(.0,.18,fract(bent.y/3.1))*smoothstep(1.,.82,fract(bent.y/3.1));
        made*=1.-.24*there*ends*(1.-smoothstep(.03,.10+dot_size,across+.10*(grain.r-.5)));
        c=mix(c,made,small);
    }
    return c*(.88+.26*grain.r);
}
void fragment(){
    // Follow Fernshore's local heath, scree and meadow colors. The study's
    // fixed path has no counterpart in a procedurally generated woodland.
    vec3 px=dFdx(place),py=dFdy(place),up=normalize(slope);
    // Grass on a steep bank is measured along and up the bank as well.
    bool bank=coastal && UV.x>.4 && up.y<.76;
    bool east=abs(up.x)>abs(up.z);
    vec2 lie=!bank?place.xz:east?place.zy:place.xy;
    vec2 lx=!bank?px.xz:east?px.zy:px.xy,ly=!bank?py.xz:east?py.zy:py.xy;
    vec3 flake=textureGrad(strata,lie*.451,lx*.451,ly*.451).rgb;
    vec3 fleck=textureGrad(strata,lie*.137,lx*.137,ly*.137).rgb;
    float sun=sunlight(canopy(place));
    float level_share=0.;
    if(mountain){
        float side=smoothstep(.80,.60,up.y);
        if(side>0. && !bank){
            float across=smoothstep(-.22,.22,abs(up.x)-abs(up.z));
            flake=mix(flake,wall(place,px,py,across,mat2(vec2(.40,.15),vec2(-.34,.17)),.0,0.),side);
            fleck=mix(fleck,wall(place,px,py,across,mat2(vec2(.108,-.084),vec2(.084,.108)),.0,0.),side);
        }
        // No leaves shade the open slopes, and the pattern would streak on walls.
        float open=max(smoothstep(.72,.5,up.y),smoothstep(tree_line*.55,tree_line*.95,place.y));
        sun=mix(sun,clamp(.40+.55*dot(up,vec3(-.572,.764,-.296))+.5*(fleck.r-.45),0.,1.),open*.85);
        level_share=smoothstep(.58,.80,up.y);
        // The long flakes would comb the bare slopes.
        mat2 even=mat2(vec2(.40,.15),vec2(-.34,.17));
        if(!bank)flake=mix(flake,textureGrad(strata,even*place.xz,even*px.xz,even*py.xz).rgb,open*(1.-side));
    }
    // Light falling along a bank would draw long streaks down it.
    if(bank)sun=mix(sun,.42+.5*(fleck.r-.4),.65);
    float dry=smoothstep(-.052,.067,COLOR.r-COLOR.g);
    float soil=smoothstep(.56,.68,fleck.r+.20*(flake.g-.5)+.15*dry);
    // Little soil shows through on a bank.
    if(bank)soil*=.45;
    if(grassy)soil*=mix(1.,.30,smoothstep(26.,60.,place.y));
    float patch_share=0.,snow_share=0.;
    vec3 grass=mix(vec3(.075,.222,.198),vec3(.497,.532,.213),
                   clamp(.19+.37*sun+.88*(fleck.r-.39)+.16*dry,0.,1.));
    grass+=vec3(.12,.094,.036)*smoothstep(.54,.59,flake.g)*fleck.r;
    vec3 earth=mix(vec3(.398,.24,.162),vec3(.839,.63,.375),
                   .17+.26*sun+.61*(fleck.r-.45)+.15*smoothstep(.58,.62,flake.g));
    earth+=vec3(.18,.16,.12)*(flake.b-.5)+vec3(.089,.057,.026)*(flake.g-.45);
    earth=mix(earth,vec3(.283,.166,.145),smoothstep(.64,.77,flake.b)*.47);
    vec3 c=mix(grass,earth,soil);
    c=mix(c,COLOR.rgb,.18);
    c=mix(c,vec3(.057,.173,.177),.51*(1.-sun)*(1.-soil));
    c+=vec3(.155,.14,.078)*smoothstep(.68,.73,flake.g)*soil;
    c=mix(c*vec3(.55,.673,.769)+vec3(0.,.023,.047),c*vec3(1.183,1.045,.92),sun);
    c*=1.15;
    float bare=0.;
    vec3 stone=vec3(0.);
    if(coastal){
        // Bare rock wherever the ground is too steep to hold soil. The edge
        // follows the texture instead of the metre grid beneath it.
        float aloft=0.,snow=0.,rise=0.;
        if(mountain){
            vec3 broad=texture(strata,place.xz*.0063+place.y*vec2(.004,.002)).rgb;
            aloft=smoothstep(tree_line*.62,tree_line*1.05,place.y+26.*(broad.r-.5));
            rise=.10*smoothstep(tree_line*.4,snow_line,place.y);
            float dot_size=max(length(px),length(py));
            vec3 mid=texture(strata,place.xz*.031+.2).rgb;
            float high=smoothstep(38.,105.,place.y+30.*(broad.g-.5)),foot=clamp((.5-COLOR.a)*2.6,0.,1.),lean=1.-up.y;
            // Thin turf, moss and heath above the trees.
            vec3 alp=mix(vec3(.225,.335,.15),vec3(.50,.515,.235),clamp(.40+1.4*(mid.g-.5)+1.0*(fleck.r-.45),0.,1.));
            alp=mix(alp,vec3(.39,.30,.27),(grassy?.12:.55)*smoothstep(.55,.66,mid.b*.6+.4*fleck.g));
            alp*=.90+.30*(flake.r-.4);
            // Bedrock comes through where the wind and water have cleared it.
            float shows=smoothstep(.50,.585,.46*mid.r+.30*broad.r+.24*fleck.b+.55*lean+.10*smoothstep(tree_line*.6,snow_line,place.y)-.25*foot-.035);
            // Gravel and grit gather around it and below the walls.
            float loose=smoothstep(.46,.60,.44*mid.r+.26*broad.r+.30*fleck.r+.50*lean+.42*foot+.05*smoothstep(tree_line*.5,snow_line,place.y)+.16*UV.y);
            vec3 rock=mix(vec3(.47,.475,.48),vec3(.66,.595,.49),clamp(.24+1.7*(broad.b-.5)+.7*(fleck.g-.5),0.,1.));
            vec3 grit=rock*(.82+.30*flake.r);
            float close=(1.-smoothstep(.035,.11,dot_size))*smoothstep(.36,.56,fleck.b*.6+.4*mid.g);
            if(close>0. && loose>0.){
                vec3 g=pieces(place.xz*(grassy?5.2:3.6)+.35*(fleck.rg-.5));
                vec3 bit=mix(vec3(.44,.45,.47),vec3(.74,.66,.54),g.y)*(.72+.46*g.z);
                grit=mix(grit,mix(grassy?vec3(.36,.345,.28):vec3(.25,.235,.20),bit,smoothstep(.015,.10+dot_size,g.x)),close*.85);
            }
            vec3 slab=rock*1.03;
            float clear=1.-smoothstep(.14,.50,dot_size);
            if(clear>0. && shows>0.){
                vec2 q=place.xz*mat2(vec2(.8,.6),vec2(-.6,.8))*vec2(.40,.62)+1.0*(textureLod(strata,place.xz*.031+.2,2.5).rg-.5)+.05*(fleck.gb-.5);
                vec3 g=pieces(q);
                vec3 tilt=normalize(up+.34*vec3(g.y-.5,0.,g.z-.5));
                vec3 plate=slab*(.78+.40*g.y)*planes(tilt)/max(planes(up),.5);
                plate*=.90+.24*(flake.g-.45);
                // Lichen in rounded colonies, moss along the cracks.
                plate=mix(plate,vec3(.70,.71,.56),.50*smoothstep(.62,.68,flake.r*.5+.5*mid.b));
                float near_crack=1.-smoothstep(.05,.20,g.x);
                plate=mix(plate,vec3(.30,.39,.15),.75*near_crack*smoothstep(.42,.54,fleck.r));
                float crack=1.-smoothstep(.012,.05+.5*dot_size,g.x);
                slab=mix(slab,plate*(1.-.50*crack),clear);
            }
            if(grassy){
                // One field decides. Its peaks are slabs, with a rim of gravel, and
                // debris lies along the foot of the walls.
                float field=.52*mid.r+.30*broad.g+.18*fleck.b+.30*max(0.,lean-.06);
                shows=smoothstep(.580,.595,field);
                loose=max(smoothstep(.560,.578,field+.03*(flake.r-.5)),smoothstep(.66,.92,foot+.8*(fleck.r-.5)));
                loose=max(loose,.75*smoothstep(.55,.95,UV.y+.9*(fleck.r-.5)));
            }
            vec3 floor_=mix(alp,grit,loose*(.55+.45*high));
            floor_=mix(floor_,slab,shows*(1.-.6*UV.y));
            float over=max(aloft*.95,high*max(loose*.8,shows));
            patch_share=over*max(loose*(.55+.45*high),shows);
            if(grassy){
                over=high*max(loose,shows);
                floor_=mix(grit,slab,shows);
                // The open slopes are greener than the sunlit floor of the woods.
                c=mix(c,alp*1.04*mix(vec3(.72,.83,.98),vec3(1.12,1.07,.93),sun),.82*smoothstep(45.,130.,place.y));
                patch_share=over;
            }
            c=mix(c,floor_*mix(vec3(.72,.83,.98),vec3(1.16,1.07,.93),sun),over);
            float cold=(place.y-snow_line+38.*(broad.r-.5)+26.*(fleck.r-.5)+8.*(flake.g-.5)-10.*(COLOR.a-.5))/46.;
            // Wind keeps some rock clear.
            snow=smoothstep(-.06,.20,cold)*(1.-.92*smoothstep(.50,.56,.6*texture(strata,place.xz*.031+.2).r+.4*fleck.g)*(1.-smoothstep(1.2,2.2,cold)))*smoothstep(.50,.30,1.-up.y+.14*(fleck.g-.5)+.08*(flake.r-.5)-.14*clamp(cold-.8,0.,1.));
            // Only drifts are left, in the shade at the foot of the highest walls.
            if(grassy)snow=.94*smoothstep(400.,425.,place.y)*smoothstep(.50,.66,foot+.6*max(0.,-dot(up.xz,vec2(-.888,-.46)))+.7*(mid.g-.5)+.25*(fleck.r-.5))*smoothstep(.15,.40,foot)*smoothstep(.80,.88,up.y);
        }
        if(grassy)rise=0.;
        bare=smoothstep(.0,.085,.775+rise*.4-up.y+.20*(fleck.r-.5)+.13*(flake.g-.5));
        // Some stretches keep their turf. See Survey.GrowTurf. Its edge is ragged.
        bare*=1.-smoothstep(.49,.53,UV.x+.22*(fleck.r-.5)+.10*(flake.g-.5));
        if(bare>0.)stone=bedrock(place,px,py,up,sun,(COLOR.a-.5)*2.,level_share);
        // Use the same sand, wet edge and fractured pigment as the classic coast.
        float dune=1.-smoothstep(.83,1.63,place.y+.45*(fleck.r-.5));
        float wet=1.-smoothstep(.03,.33,place.y+.17*(flake.g-.5));
        vec3 sand=vec3(.78,.55,.32)+vec3(.16,.18,.15)*fleck.r;
        sand=leaf_light(mix(sand,COLOR.rgb,.25)+.18*(flake.b-.5),mix(sun,.74,.7));
        c=mix(c,sand,dune);
        c=mix(c,c*vec3(.49,.64,.71)+vec3(.023,.06,.08),wet);
        // Loose rocks are not lit by the engine, so the bare share isn't either.
        if(mountain){
            if(bare>0.)stone=mix(stone,cliff(stone,place,up,max(length(px),length(py)),texture(strata,vec2(place.x+place.z,place.y)*.011).rgb,flake)
                *mix(vec3(.80,.90,1.02),vec3(.99,.99,1.0),sun),smoothstep(26.,60.,place.y)*(1.-level_share));
            c=mix(c,vec3(.665,.70,.74)*mix(vec3(.84,.92,1.03),vec3(1.05,1.02,.97),sun)*(.86+.17*fleck.r+.12*flake.b),snow);
            bare*=1.-snow;
            snow_share=snow;
        }
        c*=1.-bare;
        stone*=bare;
        EMISSION=(OUTPUT_IS_SRGB?stone:pow(stone,vec3(2.2)))*evening;
    }
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
    if(census){
        ALBEDO=vec3(0.);
        // What the old floor drew as grey or sandy ground counts as bare too.
        float rock=max(bare,patch_share);
        EMISSION=up.y<.804?vec3(0.):snow_share>.5?vec3(0.,0.,1.):rock>.5?vec3(1.,0.,0.):vec3(0.,1.,0.);
    }
}
