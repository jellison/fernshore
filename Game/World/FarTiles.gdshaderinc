// Which tiles are there in detail, in red, and which of them have detailed trees, in
// green, by the last five bits of their column and row. Those shown
// are never more than eleven apart. See FarEdge.cs.
uniform sampler2D tiles : filter_nearest, repeat_enable;
vec2 tile_at(vec2 p){
    return texelFetch(tiles,ivec2(floor(p/32.)) & ivec2(31),0).rg;
}
bool tile_here(vec2 p){ return tile_at(p).r>.5; }
