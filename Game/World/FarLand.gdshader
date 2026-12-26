shader_type spatial;
render_mode unshaded, fog_disabled;
#include "res://World/Woodland.gdshaderinc"
#include "res://World/Haze.gdshaderinc"
#include "res://World/Outcrop.gdshaderinc"
global uniform vec3 evening;
// PROTOTYPE. Ground beyond the detailed tiles.
varying vec3 ground;
varying vec3 smooth_up;
varying vec4 tone;
uniform vec4 detailed;
uniform vec2 eye_at;
uniform float ranges[5];
uniform int level=0;
uniform float tree_line=165.;
uniform float snow_line=225.;
uniform float ledges=0.;
uniform bool grassy=false;
uniform bool woody=false;
float beyond(vec2 p){
    vec2 out_by=max(detailed.xy-p,p-detailed.zw);
    return max(out_by.x,out_by.y);
}
void vertex(){
    vec3 p=VERTEX;
    float reach=ranges[level];
    float bend=level==4?0.:smoothstep(.83*reach,reach,distance(p.xz,eye_at));
    p.y=mix(p.y,UV.x,bend);
    vec2 slope=mix(-NORMAL.xz/max(NORMAL.y,.05),UV2,bend);
    smooth_up=vec3(-slope.x,1.,-slope.y);
    ground=p;
    tone=COLOR;
    // Lower on steep ground, where the coarse mesh would cut through the detailed tiles.
    float near=1.-smoothstep(0.,float(4<<level)*2.,beyond(p.xz));
    VERTEX=vec3(p.x,max(0.,p.y)-.12-min(7.,2.2*max(0.,length(slope)-.45))*near-9.*(1.-smoothstep(-16.,0.,beyond(p.xz))),p.z);
}
void fragment(){
    vec2 p=ground.xz;
    // The two overlap a little, but on a cliff the coarse one would cut through.
    if(beyond(p)<mix(-16.,-.6,smoothstep(.10,.28,1.-min(normalize(smooth_up).y,abs(normalize(cross(dFdy(ground),dFdx(ground))).y)))))discard;
    vec3 eye=CAMERA_POSITION_WORLD-ground;
    float d=length(eye);
    vec3 dir=-eye/d;
    float h=ground.y;
    vec3 fine=texture(strata,p*.041+h*vec2(.013,.021)).rgb;
    vec3 broad=texture(strata,p*.0063+h*vec2(.004,.002)).rgb;
    vec3 grove=texture(strata,p*.0018).rgb;
    // Folded facets, as on the painted ranges, over the finer shape.
    vec3 flat_up=normalize(cross(dFdy(ground),dFdx(ground)));
    if(flat_up.y<0.)flat_up=-flat_up;
    vec3 up=normalize(mix(normalize(smooth_up),flat_up,.26*(1.-smoothstep(.18,.42,1.-normalize(smooth_up).y))));
    float steep=1.-up.y;

    vec3 sun=normalize(mix(vec3(-.80,.42,.12),vec3(-.80,.17,-.35),dusk));
    float lit=dot(up,sun);
    float day=mix(smoothstep(-.10,.74,lit),smoothstep(.02,.16,lit)*.45+smoothstep(.26,.34,lit)*.35+smoothstep(.52,.60,lit)*.2,.55);
    float hollow=smoothstep(.12,.62,tone.r);

    // Woods, thinning to alpine grass.
    float trees=(1.-smoothstep(tree_line*.55,tree_line*1.02,h+26.*(broad.r-.5)))*(1.-smoothstep(.20,.34,steep));
    vec3 meadow=mix(vec3(.23,.37,.22),vec3(.56,.57,.29),clamp(.35+.9*(broad.r-.45)+.5*(fine.r-.5),0.,1.));
    vec3 alp=mix(vec3(.37,.42,.27),vec3(.60,.57,.37),clamp(.5+1.2*(broad.g-.5)+.6*(fine.r-.5),0.,1.));
    vec3 wood=mix(vec3(.085,.215,.185),vec3(.25,.38,.22),clamp(.30+.7*(fine.g-.45)+.8*(grove.g-.5),0.,1.));
    float past=smoothstep(900.,1500.,d);
    vec3 grass=mix(alp,mix(meadow,wood,clamp(tone.g*.8+.15+.35*past,0.,1.)),trees);
    // Stone wherever soil cannot lie, and more of it higher up.
    vec3 streak=texture(strata,vec2(p.x*.8+h*.7,p.y*.8-h*.6)*.013).rgb;
    vec3 stone=mix(vec3(.40,.43,.475),vec3(.69,.63,.555),clamp(.42+1.1*(streak.r-.5)+.6*(broad.b-.5),0.,1.));
    stone*=.86+.34*(fine.r-.4);
    stone=mix(stone,stone*stratum(seam(ground)),smoothstep(20.,70.,h));
    // Water has darkened the gullies.
    stone*=mix(.84,1.05,smoothstep(.30,.60,tone.r+.10*(streak.g-.5)));
    float bare=smoothstep(.17,.27,steep+.16*(fine.g-.5)+.10*(broad.r-.5)+(grassy?0.:.11*smoothstep(tree_line*.8,snow_line,h)));
    if(grassy){
        // The same patches as nearby, as far as they can be made out.
        if(!woody)grass=mix(grass,mix(meadow,vec3(.47,.50,.27),.35*smoothstep(150.,380.,h)),1.-trees);
        // Cover is how thickly the trees stand, all the way up. Past the last single tree
        // the ground alone has to show them.
        vec3 open=mix(meadow,vec3(.47,.50,.27),.35*smoothstep(150.,380.,h));
        float cover=smoothstep(.22,.62,tone.g+.30*(fine.g-.5)+.16*(fine.r-.5));
        float shown=smoothstep(1450.,2050.,d);
        if(woody)grass=mix(open,wood,clamp(mix(tone.g*.62+.06,.95*cover,shown),0.,1.)*(1.-smoothstep(.20,.34,steep)));
        vec3 mid=texture(strata,p*.031+.2).rgb;
        bare=max(smoothstep(.17,.27,steep+.12*(fine.g-.5)),smoothstep(30.,80.,h)*.8*smoothstep(.562,.594,.52*mid.r+.30*broad.g+.18*fine.b)*(woody?1.-.9*cover*shown:1.));
    }
    if(ledges>0.){
        // The cliffs are too fine for this mesh, so paint their ledges on.
        float at=h/19.+1.5*(broad.r-.5)+.7*(grove.r-.5)+.30*(fine.r-.5),f=fract(at);
        float patchy=smoothstep(.36,.47,texture(strata,p*.0045+floor(at)*.37).r);
        float tread=smoothstep(.02,.10,f)*smoothstep(.56,.40,f)*patchy;
        float shown=ledges*(1.-smoothstep(.46,.66,steep))*(1.-smoothstep(1500.,3200.,d))*smoothstep(8.,26.,h)*(1.-smoothstep(tree_line,snow_line,h));
        stone*=1.-.17*shown*patchy*smoothstep(.72,.97,f);
        stone*=1.+.10*shown*smoothstep(.55,.64,f)*(1.-smoothstep(.80,.9,f));
        bare*=1.-.92*tread*shown;
    }
    vec3 c=mix(grass,stone,bare);
    // Snow rests on what is gentle enough and fills the gullies first.
    vec3 grit=texture(strata,p*.13).rgb;
    float cold=(h-snow_line+38.*(broad.r-.5)+26.*(fine.r-.5)+14.*(grit.r-.5)-24.*(tone.r-.5))/46.;
    float hold=smoothstep(.52,.30,steep+.16*(fine.g-.5)+.10*(grit.g-.5)-.16*clamp(cold-.8,0.,1.));
    float snow=smoothstep(-.10,.26,cold)*hold;
    if(grassy)snow=.9*smoothstep(400.,428.,h)*smoothstep(.42,.60,1.4*(.5-tone.r)+.75*max(0.,-dot(up.xz,vec2(-.888,-.46)))+.7*(fine.g-.5))*(1.-smoothstep(.10,.2,steep));
    c=mix(c,vec3(.93,.95,.965),snow);

    vec3 shade=mix(vec3(.40,.50,.68),vec3(.32,.32,.52),dusk),glow=mix(vec3(1.24,1.11,.92),vec3(1.30,.80,.56),dusk);
    // Shaded rock close by is not as blue as rock far away. It meets the detailed tiles.
    shade=mix(vec3(.60,.62,.66)*mix(vec3(1.),vec3(.8,.62,.8),dusk),shade,mix(1.,smoothstep(140.,grassy?2200.:800.,d),smoothstep(.2,.4,steep)));
    if(grassy)c*=mix(vec3(1.),vec3(1.06,1.03,.98),smoothstep(.2,.4,steep));
    c*=mix(shade,glow,day)*mix(.80,1.05,hollow);
    c+=vec3(.012,.022,.046)*(1.-day);

    // Sea, as on the detailed tiles.
    vec3 swell=texture(strata,p*vec2(.054,.023)-vec2(.029,-.009)*TIME*.48).rgb;
    float sheen=pow(1.-clamp(-dir.y,0.,1.),3.);
    vec3 sea=mix(vec3(.097,.56,.52),vec3(.059,.236,.325),smoothstep(.87,6.4,swell.r-h));
    // The detailed water near its edge, and the sky's own light farther out.
    vec3 close=mix(sea,vec3(.49,.654,.714),sheen*(.39+.34*swell.r))*mix(evening,vec3(1.05,.72,.80),dusk*sheen*.7);
    vec3 distant=mix(sea*mix(vec3(1.),vec3(.8,.55,.75),dusk),air(dir,4200.),sheen*(.44+.30*swell.r));
    sea=mix(close,distant,smoothstep(120.,1500.,d));
    sea+=smoothstep(120.,900.,d)*vec3(.30,.19,.08)*pow(sunward(dir),18.)*smoothstep(.45,.62,swell.g)*(.5+dusk);
    if(h<1.2){
        vec3 sand=vec3(.74,.60,.40)*(.8+.4*fine.r)*mix(vec3(1.),vec3(.62,.47,.52),dusk);
        c=mix(sand,c,smoothstep(.5,1.2,h+.4*(fine.r-.5)));
        c=mix(sea,c,smoothstep(-.10,.14,h));
    }
    float veil=thickness(d,h);
    veil=max(veil,smoothstep(ranges[4]*.80,ranges[4]*.97,distance(p,eye_at)));
    vec3 shown=mix(linear(c),linear(air(dir,d)),veil);
    ALBEDO=OUTPUT_IS_SRGB?pow(shown,vec3(1./2.2)):shown;
}
