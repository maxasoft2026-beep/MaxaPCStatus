precision highp float;uniform float sc;uniform vec2 VS;uniform sampler2D B;uniform vec2 H;
vec4 cub(float v){vec4 n=vec4(1.,2.,3.,4.)-v,s=n*n*n;float x=s.x,y=s.y-4.*s.x,z=s.z-4.*s.y+6.*s.x;return vec4(x,y,z,6.-x-y-z)/6.;}
void main(){vec2 T=H,p=gl_FragCoord.xy/(VS*sc)*T-.5,f=fract(p);p-=f;vec4 a=cub(f.x),b=cub(f.y),c=p.xxyy+vec2(-.5,1.5).xyxy,s=vec4(a.xz+a.yw,b.xz+b.yw),o=(c+vec4(a.yw,b.yw)/s)/T.xxyy;
float x=s.x/(s.x+s.y),y=s.z/(s.z+s.w);vec3 q=mix(mix(texture2D(B,o.yw).rgb,texture2D(B,o.xw).rgb,x),mix(texture2D(B,o.yz).rgb,texture2D(B,o.xz).rgb,x),y),d=texture2D(B,gl_FragCoord.xy/(VS*sc)).rgb;gl_FragColor=vec4(mix(q,d,.12),1.);}
