shader_type spatial;
render_mode diffuse_lambert, specular_disabled, shadows_disabled;
// The squares around the player. They leave out the tiles that are there in detail. Only
// they pay for that, because a shader that discards is slower everywhere.
#include "res://World/FarLand.gdshaderinc"
#include "res://World/FarTiles.gdshaderinc"
void fragment(){
    // A pixel's breadth goes on below the tiles, so that none falls between the two.
    vec2 lap=clamp(abs(dFdx(ground.xz))+abs(dFdy(ground.xz)),.15,4.);
    if(tile_here(ground.xz+lap) && tile_here(ground.xz-lap) && tile_here(ground.xz+vec2(lap.x,-lap.y)) && tile_here(ground.xz-vec2(lap.x,-lap.y)))discard;
    paint(ground,smooth_up,mark,detail,CAMERA_POSITION_WORLD,ALBEDO,EMISSION,FOG);
}
