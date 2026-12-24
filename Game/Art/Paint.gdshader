shader_type spatial;
render_mode unshaded;
global uniform vec3 evening;
uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
// The coat index follows the saved animal. Bracken and coat 1 keep
// Reedcrest's original teal. Limit recoloring to the blue-green feathers.
uniform int coat = -1;
vec3 markings(vec3 base){
    float mask=smoothstep(.023,.091,min(base.g,base.b)-base.r);
    float value=dot(base,vec3(.22,.66,.12));
    vec3 dye=base;
    if(coat==0) dye=mix(vec3(.117,.054,.08),vec3(1.,.635,.245),value*1.45);
    if(coat==2) dye=mix(vec3(.102,.094,.166),vec3(.958,.883,.663),value*1.56);
    if(coat==3) dye=mix(vec3(.125,.051,.105),vec3(.822,.232,.145),value*1.54);
    return mix(base,dye,mask*smoothstep(.043,.153,value));
}
void fragment(){
 vec3 color=texture(atlas,UV).rgb;
 if(!OUTPUT_IS_SRGB){color=pow(max(color,vec3(.00001)),vec3(.454545));}
 if(coat>=0 && coat!=1)color=markings(color);
 vec3 n=normalize(NORMAL);
 vec3 key=normalize(vec3(-.39,.83,.566));
 float d=dot(n,key);
 float side=dot(n,normalize(vec3(-.48,.69,-.528)));
 float low=1.-smoothstep(-.32,-.304,d);
 float high=smoothstep(.16,.177,d);
 float top=smoothstep(.811,.831,d);
 float edge=smoothstep(.267,.294,side);
 float tint=smoothstep(.05,.593,side);
 vec3 lit=color*mix(vec3(.56,.49,.59),vec3(.899,.813,.839),1.-low);
 lit=mix(lit,color,high);
 lit*=.945+.09*d;
 lit+=vec3(.053,.027,.008)*top;
 float mask=smoothstep(.12,.36,max(color.r,max(color.g,color.b)));
 lit=mix(lit,mix(lit,vec3(1.,.827,.402),.83)*1.12,tint*edge*(.36+.64*mask));
 lit+=vec3(.103,.079,.031)*pow(max(d,0.),12.)*mask;
 // WorldEnvironment provides the same atmospheric perspective as the terrain.
 ALBEDO=OUTPUT_IS_SRGB ? lit : pow(max(lit,vec3(.0)),vec3(2.2));
    ALBEDO*=evening;
}
