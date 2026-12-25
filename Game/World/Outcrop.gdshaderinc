// PROTOTYPE. Broken rock for the mountains: beds and blocks on walls, cracked
// slabs and gravel on ledges. Sizes are in metres.
float dice(vec2 p){
    vec3 q=fract(vec3(p.xyx)*.1031);
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
vec2 dice2(vec2 p){
    vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.xx+q.yz)*q.zy);
}
// Distance to the nearest crack, and two numbers that belong to the piece.
vec3 pieces(vec2 p){
    vec2 cell=floor(p),f=p-cell;
    float first=9.,second=9.;vec2 mine=vec2(0.);
    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
        vec2 g=vec2(float(i),float(j)),at=g+.12+.76*dice2(cell+g)-f;
        // Pieces are longer than they are wide.
        float d=abs(at.x)*.55+abs(at.y)*.62+.42*length(at);
        if(d<first){second=first;first=d;mine=cell+g;}
        else second=min(second,d);
    }
    return vec3((second-first)*.5,dice(mine+3.7),dice(mine-8.1));
}
// Beds of uneven thickness, each broken into blocks. X is the distance to the
// nearest gap, y and z belong to the block, w is how far up its bed.
vec4 beds(vec2 p,float thick,float seed){
    float b=p.y/thick,row=floor(b),f=b-row;
    float low=.42*(dice(vec2(row,seed))-.5),high=1.+.42*(dice(vec2(row+1.,seed))-.5);
    if(f<low){row-=1.;f+=1.;high=1.+low;low=.42*(dice(vec2(row,seed))-.5);}
    else if(f>high){row+=1.;f-=1.;low=high-1.;high=1.+.42*(dice(vec2(row+1.,seed))-.5);}
    float wide=thick*mix(1.0,2.9,dice(vec2(row,seed+4.)));
    float c=p.x/wide+17.*dice(vec2(row,seed+9.)),col=floor(c),g=c-col;
    float left=.5*(dice(vec2(col,row+seed))-.5),right=1.+.5*(dice(vec2(col+1.,row+seed))-.5);
    if(g<left){col-=1.;g+=1.;right=1.+left;left=.5*(dice(vec2(col,row+seed))-.5);}
    else if(g>right){col+=1.;g-=1.;left=right-1.;right=1.+.5*(dice(vec2(col+1.,row+seed))-.5);}
    float gap=min(min(f-low,high-f)*thick,min(g-left,right-g)*wide);
    return vec4(gap,dice(vec2(col,row)+seed),dice(vec2(row,col)-seed),(f-low)/(high-low));
}
// Broad bands of color through the whole mountain, the same near and far.
float seam(vec3 p){
    float y=p.y+.05*p.x+.032*p.z+26.*(texture(strata,p.xz*.0011).g-.5)+9.*(texture(strata,p.xz*.0043).r-.5);
    return texture(strata,vec2((p.x-p.z)*.0009+.13,y*.0088)).r*.62+.38*texture(strata,vec2((p.x+p.z)*.0021,y*.027+.4)).g;
}
vec3 stratum(float band){
    return mix(vec3(.86,.90,.97),vec3(1.10,1.02,.92),smoothstep(.34,.60,band))*(.90+.22*smoothstep(.30,.66,band));
}
