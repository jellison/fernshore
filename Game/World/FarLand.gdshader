shader_type spatial;
render_mode diffuse_lambert, specular_disabled, shadows_disabled;
#include "res://World/FarLand.gdshaderinc"
void fragment(){
    paint(ground,smooth_up,mark,detail,CAMERA_POSITION_WORLD,ALBEDO,EMISSION,FOG);
}
