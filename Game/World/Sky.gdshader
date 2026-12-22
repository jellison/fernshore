shader_type sky;
uniform bool open_sea=false;

float hash(vec2 p){
    vec3 v = fract(p.xyx*vec3(.213, .307, .103));
    v += dot(v,v.yzx+19.19);
    return fract((v.x+v.y)*v.z);
}

float hills(vec2 p){
    vec2 i=floor(p);
    vec2 f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.0),f.x),f.y);
}

void sky(){
    vec3 d = EYEDIR;
    float h = max(d.y,0.);
    vec3 sun = normalize(vec3(-.68,.29,-.88));
    float light = clamp(dot(d,sun),0.,1.);
    vec3 blue = mix(vec3(.875,.865,.802),vec3(.386,.582,.688),smoothstep(.02,.485,h));
    blue=mix(blue,vec3(.166,.315,.478),smoothstep(.44,1.,h));
    vec2 p=d.xz/(h+.105)*vec2(1.8,2.1);
    float banks=hills(p);
    float n=.48*banks+.28*hills(p*2.1+5.)+.16*hills(p*4.17)+.08*hills(p*9.);
    float band=smoothstep(.025,.18,h);
    float cloud=band*(.26*smoothstep(.34,.59,n)+.74*smoothstep(.475,.516,n));
    vec3 base=mix(vec3(.574,.667,.729),vec3(.956,.832,.67),pow(light,7.));
    vec3 crest=mix(vec3(.91,.932,.914),vec3(1.,.936,.783),light);
    vec3 paint=mix(base,crest,.51*smoothstep(.46,.75,n)+.49*smoothstep(.55,.61,n));
    float edge=smoothstep(.455,.495,n)*(1.-smoothstep(.494,.524,n));
    vec3 color=mix(blue,paint,cloud*.91);
    color+=vec3(.107,.083,.047)*edge*band*light;
    color+=vec3(.091,.078,.046)*pow(light,11.)+vec3(.169,.121,.052)*pow(light,118.);
    color=mix(color,vec3(1.,1.,.923),smoothstep(.99918,.99935,light));
    // The lower hemisphere continues the fully fogged water between
    // the last terrain tile and the true horizon.
    if(open_sea)color=mix(vec3(131.,166.,159.)/255.,color,smoothstep(-.002,.014,d.y));
    COLOR=color;
}
