shader_type spatial;
render_mode unshaded, cull_disabled;
uniform sampler2D sea_floor : filter_linear, repeat_disable;
uniform float span=256.0;
varying vec3 surface_point;

void vertex(){
    surface_point=(MODEL_MATRIX * vec4(VERTEX,1.0)).xyz;
}

float noise_cell(vec2 p) {
    vec3 v=fract(p.xyx*vec3(.11369,.13787,.15731));
    v+=dot(v,v.yzx+19.19);
    return fract((v.x+v.y)*v.z);
}

float swells(vec2 p) {
    vec2 b=floor(p);
    vec2 f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(noise_cell(b),noise_cell(b+vec2(1,0)),f.x),
               mix(noise_cell(b+vec2(0,1)),noise_cell(b+vec2(1,1)),f.x),f.y);
}

void fragment(){
    vec2 p=surface_point.xz;
    float eye_distance=length(VERTEX);
    vec2 u=(p+span*.5+.5)/(span+1.0);
    float depth=-texture(sea_floor,u).r;
    depth=mix(depth,18.0,smoothstep(span*.5-2.,span*.5+9.,max(abs(p.x),abs(p.y))));
    float time=TIME*.67;
    float a=swells(p*vec2(.73,1.8)+vec2(time*.61,-time*.25));
    float b=swells(p*vec2(.27,2.7)+vec2(-time*.44,time*.51)+a*.6);
    float c=swells(p*vec2(.19,.29)+vec2(time*.21));
    float chop=swells(p*vec2(2.37,5.7)+vec2(time*.95,time*.45)+a*1.5);
    float wave=(a*.54+b*.34+chop*.12);
    depth+=.06*(wave-.5);
    vec3 sand=vec3(.44,.56,.48);
    vec3 lagoon=vec3(.135,.405,.40);
    vec3 deep=vec3(.068,.235,.285);
    vec3 tint=mix(sand,lagoon,smoothstep(-.2,1.6,depth));
    tint=mix(tint,deep,smoothstep(1.,7.,depth+c*2.));
    float fresnel=pow(1.-clamp(dot(normalize(CAMERA_POSITION_WORLD-surface_point),vec3(0,1,0)),0.,1.),3.);
    tint=mix(tint,vec3(.50,.62,.69),fresnel*(.40+c*.29));
    vec3 to_eye=normalize(CAMERA_POSITION_WORLD-surface_point);
    float sunward=pow(max(dot(to_eye,normalize(vec3(.61,.05,.79))),0.),12.);
    tint=mix(tint,vec3(.89,.74,.56),sunward*(.097+.31*wave));
    float fade=1.-smoothstep(40.,128.,eye_distance);
    tint+=((wave-.5)*.19+(b-.5)*.06)*fade;
    float sparkle=smoothstep(.82-sunward*.12,.88-sunward*.12,wave)*fade;
    tint=mix(tint,vec3(1.,.94,.77),sparkle*(.54+sunward*.46));
    float front=depth+.085*sin(p.y*1.9+time*1.5)+.17*(b-.5)+.09*(chop-.5);
    float rim=1.-smoothstep(.02,.095,abs(front-.105));
    float lace=1.-smoothstep(.009,.031,abs(front-.255-.047*sin(time*1.7)));
    tint=mix(tint,vec3(.91,.99,.91),max(rim*(.4+.6*chop),lace*b)*fade);
    ALBEDO=OUTPUT_IS_SRGB?tint:pow(tint,vec3(2.2));
}
