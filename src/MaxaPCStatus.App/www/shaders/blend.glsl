precision highp float;uniform float sc,K;uniform vec2 VS;uniform sampler2D B,P;
void main(){vec2 u=gl_FragCoord.xy/(VS*sc);gl_FragColor=mix(texture2D(P,u),texture2D(B,u),K);}
