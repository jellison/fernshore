// What the ground looks like. Heath.gdshader paints the detailed tiles with it and
// FarLand.gdshader everything beyond, so the two meet in the same color.
#include "res://World/Woodland.gdshaderinc"
uniform bool coastal=false;
// A pattern on a wall, measured along and up it, because a face is far too
// steep for the ground map to follow. The two sides blend around a corner.
// Elsewhere one side is enough. The caller passes how far the place moves from
// pixel to pixel, because a texture read in a branch cannot tell.
vec3 wall(vec3 p,vec3 px,vec3 py,float across,mat2 size,float from){
    vec3 c=vec3(0.);
    if(across<1.)c=textureGrad(strata,size*p.xy+from,size*px.xy,size*py.xy).rgb*(1.-across);
    if(across>0.)c+=textureGrad(strata,size*p.zy+from+.37,size*px.zy,size*py.zy).rgb*across;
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
// several scales. Nothing in it may repeat in rows or line up along the wall. Also tells
// how far each spot stands out.
vec3 bedrock(vec3 p,vec3 px,vec3 py,vec3 n,float sun,float bend,out float height){
    float across=smoothstep(-.22,.22,abs(n.x)-abs(n.z));
    vec3 huge=wall(p,px,py,across,mat2(vec2(.039,.021),vec2(-.021,.039)),.17);
    vec3 broad=wall(p,px,py,across,mat2(vec2(.104,-.078),vec2(.078,.104)),.31);
    // Half a kilometre away the smaller marks run into one another. Take their mean.
    float dot_size=max(length(px),length(py)),marks=1.-smoothstep(.30,.60,dot_size);
    vec3 patchy=vec3(.47,.52,.50),grain=patchy;
    if(marks>0.){
        patchy=mix(patchy,wall(p,px,py,across,mat2(vec2(.27,.31),vec2(-.31,.27)),.53),marks);
        // The flakes are drawn long in the texture. Turn and squeeze them, so that
        // they come out even and never read as layers.
        grain=mix(grain,wall(p,px,py,across,mat2(vec2(.40,.15),vec2(-.34,.17)),.71),marks);
    }

    // Light the wall as if it really had this relief.
    vec3 q=askew*p;
    vec4 swell=lumps(q*.52),knob=vec4(0.,0.,0.,.5),chip=knob;
    if(marks>0.)knob=mix(knob,lumps(askew*q*1.25+7.),marks);
    // The chips are smaller than a pixel from afar.
    float fine=1.-smoothstep(.08,.14,dot_size);
    if(fine>0.)chip=mix(chip,lumps(q.zxy*3.1+3.),fine);
    vec3 rough=(swell.xyz*.62)*askew+(knob.xyz*.55)*(askew*askew)+(chip.yzx*.27)*askew;
    vec3 tilt=normalize(n-(rough-n*dot(rough,n))*.75);
    height=.55*swell.w+.30*knob.w+.15*chip.w;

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
// Which stone of a bed of gravel a point lies on: how far from its middle, where one is its
// edge, and two numbers that belong to the stone. The four nearest are enough, because
// each stays inside its own cell.
vec3 pebble(vec2 p){
    vec2 cell=floor(p),f=p-cell,low=step(f,vec2(.5));
    vec3 found=vec3(9.,0.,0.);
    for(int j=0;j<=1;j++)for(int i=0;i<=1;i++){
        vec2 g=vec2(float(i),float(j))-low;
        float a=chance(vec3(cell+g,3.)),b=chance(vec3(cell+g,71.));
        vec2 to=(g+.3+.4*vec2(a,b)-f)*mix(vec2(1.,1.5),vec2(1.5,1.),a);
        float d=max(length(to),1.25*abs(dot(to,vec2(.8,.6)*(a-.5)*2.+vec2(-.6,.8)*(.5-b))))/(.13+.32*b*b);
        if(d<found.x)found=vec3(d,a,b);
    }
    return found;
}
// The cliffs of the mountains are up to five times as tall as those of the lowland. They
// are the same rock, cooler and paler, broken into large planes. A few long seams wander
// through it. They start and stop, and none of them closes into a net or an even row.
// All of it comes from lumps in space. A pattern laid on from one side or the other would
// show a straight line down the wall where the side changes.
vec3 crag(vec3 stone,float relief,vec3 flake,vec3 fleck,vec3 p,vec3 n,float dot_size,float sun){
    vec3 q=askew*p;
    vec4 huge=lumps(q*.047+11.),large=lumps(askew*q*.19+5.);
    vec3 rough=(huge.xyz*.75)*askew+(large.xyz*.85)*(askew*askew);
    vec3 tilt=normalize(n-(rough-n*dot(rough,n))*.8);
    float gray=dot(stone,vec3(.34,.42,.24)),close=1.-smoothstep(.01,.06,dot_size);
    // The rock keeps more of its own marks from close by. Far away they would be noise.
    vec3 c=mix(mix(stone,vec3(gray)*vec3(1.01,1.,.97),.5),vec3(.714,.678,.616)*mix(.62,.84,sun),mix(.56,.26,close));
    // Crisp on one side of a plane and soft on the other, as if painted.
    float lit=dot(tilt,vec3(-.572,.764,-.296)),flat_lit=dot(n,vec3(-.572,.764,-.296));
    c*=(.84+.30*huge.w)*mix(1.,planes(tilt)/max(planes(n),.5),.22)*(1.+.42*(smoothstep(-.7,.9,lit)-smoothstep(-.7,.9,flat_lit)));
    // Flakes have come off in the hollows and left paler scars on what stands out.
    c*=1.+close*(.55*(relief-.5)+.10*smoothstep(.55,.59,fleck.g+.4*(relief-.5))-.13*smoothstep(.55,.60,fleck.b-.4*(relief-.5))+.22*(flake.g-.5));
    // The lip of a harder bed is lit and throws a little shade.
    float y=p.y+.05*p.x+.032*p.z+11.*(huge.w-.5)+3.2*(large.w-.5)+.65*(relief-.5);
    float near=1.-smoothstep(.25,.9,dot_size);
    if(near>0.){
        float b=y/5.3,row=floor(b),f=b-row;
        float strong=near*smoothstep(.1,.8,sin(6.3*(chance(vec3(row,3.,8.))+1.5*huge.w+.9*large.w)));
        c*=1.-.46*strong*smoothstep(.80,.97,f)*(1.-smoothstep(.975,.998,f));
        c*=1.+.17*strong*(1.-smoothstep(.0,.10,f));
        // Fine cracks between them, wide in one place and closed in the next. They vanish
        // a little way off.
        float t=y/1.9,line=floor(t),edge=abs(t-line-.5);
        float open=near*(1.-smoothstep(.04,.22,dot_size))*smoothstep(.2,.9,sin(6.3*(chance(vec3(line,5.,2.))+1.1*huge.w+1.7*large.w)));
        c*=1.-.44*open*(1.-smoothstep(.0,.006+.034*relief*open+.5*dot_size,edge));
    }
    return c;
}
// The ground of a continent at one place, near or far. The engine lights what this
// returns, and stone comes lit already. px and py say how far the place moves from one
// pixel to the next. Turf holds how firmly grass clings to a face and how much the place
// is mountain, rough how bare it is and how much rubble lies there. Tint has the color of
// the ground and in alpha how it bends. Away is the distance to the eye.
vec3 ground_cover(vec3 place,vec3 up,vec3 px,vec3 py,vec2 turf,vec2 rough,vec4 tint,float away,out vec3 stone){
    stone=vec3(0.);
    // Follow Fernshore's local heath, scree and meadow colors. The study's
    // fixed path has no counterpart in a procedurally generated woodland.
    float dot_size=max(length(px),length(py));
    // Grass on a steep bank is measured along and up the bank as well.
    bool bank=coastal && turf.x>.4 && up.y<.76;
    bool east=abs(up.x)>abs(up.z);
    vec2 lie=!bank?place.xz:east?place.zy:place.xy;
    vec2 lx=!bank?px.xz:east?px.zy:px.xy,ly=!bank?py.xz:east?py.zy:py.xy;
    // Seen from afar the marks and the patches of light would repeat every few metres in
    // rows. Larger ones take over, turned so that they never line up.
    float afar=coastal?smoothstep(110.,420.,away):0.;
    vec3 flake=vec3(.47,.52,.50),fleck=vec3(0.),leaf=vec3(0.);
    if(afar<1.){
        flake=mix(textureGrad(strata,lie*.451,lx*.451,ly*.451).rgb,flake,afar);
        fleck=textureGrad(strata,lie*.137,lx*.137,ly*.137).rgb;
        leaf=canopy(place);
    }
    if(afar>0.){
        const mat2 turned=mat2(vec2(.0131,.0077),vec2(-.0077,.0131)),wider=mat2(vec2(.0061,-.0101),vec2(.0101,.0061));
        fleck=mix(fleck,textureGrad(strata,turned*lie,turned*lx,turned*ly).rgb,afar);
        leaf=mix(leaf,textureGrad(strata,wider*place.xz,wider*px.xz,wider*py.xz).rgb,afar);
    }
    float sun=sunlight(leaf);
    // Zero in the woods and one on a mountain. The woods never pay for the rest of it.
    float mountain=coastal?turf.y:0.;
    if(mountain>0.){
        // The light pattern would streak down a tall wall, and so would the ground map.
        float wall_share=mountain*smoothstep(.80,.60,up.y);
        if(wall_share>0. && !bank){
            float across=smoothstep(-.22,.22,abs(up.x)-abs(up.z));
            flake=mix(flake,wall(place,px,py,across,mat2(vec2(.40,.15),vec2(-.34,.17)),.0),wall_share);
            fleck=mix(fleck,wall(place,px,py,across,mat2(vec2(.108,-.084),vec2(.084,.108)),.0),wall_share);
            sun=mix(sun,clamp(.42+.52*dot(up,vec3(-.572,.764,-.296))+.5*(fleck.r-.45),0.,1.),wall_share);
        }
        // Fewer crowns shade the ledges.
        sun=mix(sun,max(sun,.52+.5*(fleck.r-.4)),mountain*.45);
    }
    // Light falling along a bank would draw long streaks down it.
    if(bank)sun=mix(sun,.42+.5*(fleck.r-.4),.65);
    float dry=smoothstep(-.052,.067,tint.r-tint.g);
    float soil=smoothstep(.56,.68,fleck.r+.20*(flake.g-.5)+.15*dry);
    // Little soil shows through on a bank.
    if(bank)soil*=.45;
    // The ledges are green. Where they are bare, stone comes through instead of soil.
    soil*=1.-.72*mountain;
    // Patches as large as those would be fields.
    soil*=1.-.72*afar;
    sun=mix(sun,.5,.55*afar);
    vec3 grass=mix(vec3(.075,.222,.198),vec3(.497,.532,.213),
                   clamp(.19+.37*sun+.88*(fleck.r-.39)+.16*dry,0.,1.));
    grass+=vec3(.12,.094,.036)*smoothstep(.54,.59,flake.g)*fleck.r;
    vec3 earth=mix(vec3(.398,.24,.162),vec3(.839,.63,.375),
                   .17+.26*sun+.61*(fleck.r-.45)+.15*smoothstep(.58,.62,flake.g));
    earth+=vec3(.18,.16,.12)*(flake.b-.5)+vec3(.089,.057,.026)*(flake.g-.45);
    earth=mix(earth,vec3(.283,.166,.145),smoothstep(.64,.77,flake.b)*.47);
    vec3 c=mix(grass,earth,soil);
    c=mix(c,tint.rgb,.18);
    c=mix(c,vec3(.057,.173,.177),.51*(1.-sun)*(1.-soil));
    c+=vec3(.155,.14,.078)*smoothstep(.68,.73,flake.g)*soil;
    c=mix(c*vec3(.55,.673,.769)+vec3(0.,.023,.047),c*vec3(1.183,1.045,.92),sun);
    c*=1.15;
    if(mountain>0.){
        // Short turf, cooler and paler than the floor of the woods.
        vec3 sward=mix(vec3(.205,.345,.175),vec3(.505,.545,.245),clamp(.36+.5*(sun-.5)+1.1*(fleck.r-.42)+.4*(flake.g-.5),0.,1.));
        sward*=mix(vec3(.72,.84,.96),vec3(1.14,1.08,.92),sun);
        c=mix(c,sward,.62*mountain*(1.-soil));
        // Where the turf wears thin, soil shows first, then gravel and in a few places the
        // rock below. Tufts and stones break up every edge.
        float ragged=.55*(fleck.r-.47)+.40*(flake.g-.52),worn=max(rough.x+ragged,.8*rough.y+ragged-.1);
        float thin=smoothstep(.12,.52,worn);
        if(thin>0.){
            float close=1.-smoothstep(.03,.12,dot_size);
            vec3 rock=mix(vec3(.43,.435,.43),vec3(.64,.59,.49),clamp(.3+1.6*(fleck.g-.45)+.6*(flake.r-.5),0.,1.));
            vec3 loose=mix(vec3(.37,.345,.245),rock,.30+.45*smoothstep(.35,.75,worn))*(.84+.34*flake.r);
            if(close>0.){
                // Stones of all sizes, more of them where little else is left.
                vec3 g=pebble(place.xz*5.1+.9*(fleck.rg-.5));
                float lies=close*smoothstep(1.1,.6,g.y+.4*(1.-thin))*(1.-smoothstep(.75,1.,g.x));
                loose=mix(loose,mix(vec3(.43,.435,.45),vec3(.72,.65,.53),fract(g.y*7.7))*(.66+.34*g.z+.40*(.6-g.x)),lies);
            }
            float sheet=smoothstep(.62,.80,rough.x+.9*ragged);
            if(sheet>0.){
                // A bare back of rock with a crack or two that run out.
                vec4 back=lumps(vec3(place.xz*.55,3.)),bump=lumps(vec3(place.xz*1.9,8.));
                rock*=(.80+.30*back.w)*mix(1.,planes(normalize(up-.5*vec3(back.x+.5*bump.x,0.,back.y+.5*bump.y)))/max(planes(up),.5),.7);
                float split=abs(back.w+.16*bump.w-.58)/(length(back.xy)+.2);
                rock*=1.-.5*close*smoothstep(.45,.62,bump.w)*(1.-smoothstep(.01,.035+dot_size,split));
                loose=mix(loose,rock,sheet*.85);
            }
            c=mix(c,loose*mix(vec3(.72,.83,.98),vec3(1.16,1.07,.93),sun),thin*mix(.78,1.,sheet));
        }
    }
    float bare=0.;
    if(coastal){
        // Bare rock wherever the ground is too steep to hold soil. The edge
        // follows the texture instead of the metre grid beneath it.
        bare=smoothstep(.0,.085,.775-up.y+.20*(fleck.r-.5)+.13*(flake.g-.5));
        // Some stretches keep their turf. See Survey.GrowTurf. Its edge is ragged.
        bare*=1.-smoothstep(.49,.53,turf.x+.22*(fleck.r-.5)+.10*(flake.g-.5));
        if(bare>0.){
            float relief;
            stone=bedrock(place,px,py,up,sun,(tint.a-.5)*2.,relief);
            if(mountain>0.)stone=mix(stone,crag(stone,relief,flake,fleck,place,up,dot_size,sun),mountain);
            // The air takes the warmth out of a far wall. Give some of it back.
            stone*=mix(vec3(1.),vec3(1.09,1.02,.90),afar);
        }
        // Use the same sand, wet edge and fractured pigment as the classic coast.
        float dune=1.-smoothstep(.83,1.63,place.y+.45*(fleck.r-.5));
        float wet=1.-smoothstep(.03,.33,place.y+.17*(flake.g-.5));
        vec3 sand=vec3(.78,.55,.32)+vec3(.16,.18,.15)*fleck.r;
        sand=leaf_light(mix(sand,tint.rgb,.25)+.18*(flake.b-.5),mix(sun,.74,.7));
        c=mix(c,sand,dune);
        c=mix(c,c*vec3(.49,.64,.71)+vec3(.023,.06,.08),wet);
        // Loose rocks are not lit by the engine, so the bare share isn't either. The
        // caller adds it.
        c*=1.-bare;
        stone*=bare;
    }
    return c;
}
