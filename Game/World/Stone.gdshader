shader_type spatial;
render_mode unshaded;
global uniform vec3 evening;
#include "res://World/Woodland.gdshaderinc"
varying vec3 place;
varying vec3 normal;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    normal=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment(){
    vec2 uv=vec2(place.x+.42*place.z,place.y-.37*place.z+.13*place.x);
    vec3 rock=texture(strata,uv*.34).rgb;
    float sun=sunlight(canopy(place));
    vec3 c=COLOR.rgb*planes(normal);
    c*=vec3(.74,.773,.787)+.49*rock.g+.33*(rock.b-.5);
    c+=vec3(.098,.075,.053)*smoothstep(.69,.72,rock.g);
    float moss=smoothstep(.48,.57,rock.r+.19*normal.y+.1*(rock.g-.6));
    c=mix(c,c*vec3(.83,1.,.44)+vec3(.035,.053,.012),moss*.78);
    c=mix(c,c*vec3(1.47,1.19,.96)+vec3(.032,.014,.0),sun);
    c+=vec3(.015,.022,.046)*(1.-sun);
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
    ALBEDO*=evening;
}
