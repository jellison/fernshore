shader_type spatial;
render_mode unshaded, cull_disabled;
#include "res://World/Woodland.gdshaderinc"

varying vec3 place;
varying vec3 face;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    face=normalize(MODEL_NORMAL_MATRIX*NORMAL);
}
void fragment(){
    vec2 p=vec2(place.x-.42*place.z,place.y+.18*place.z+.10*place.x);
    vec3 rock=texture(strata,p*.27).rgb;
    float seam=smoothstep(.76,.94,fract(p.y*.75+rock.g*.25));
    float salt=smoothstep(.62,.68,rock.g);
    float weed=smoothstep(.51,.61,rock.r+.23*face.y)*smoothstep(.4,2.,place.y);
    vec3 col=COLOR.rgb*planes(face)*(.72+.64*rock.g+.29*(rock.b-.5)-.16*seam);
    col=mix(col,vec3(.36,.445,.19)*planes(face),weed*.68);
    col+=vec3(.13,.105,.069)*salt;
    col*=mix(vec3(.55,.67,.71),vec3(1.),smoothstep(.11,.44,place.y-.19*rock.b));
    col=leaf_light(col,.38+.39*smoothstep(.28,.58,rock.r));
    ALBEDO=OUTPUT_IS_SRGB?col:pow(max(col,vec3(.0)),vec3(2.2));
}
