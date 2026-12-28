#ifndef BTS_SALTGLASS_LAMP
#define BTS_SALTGLASS_LAMP
// Height from the foot and horizontal position within a single pane.
half3 SaltglassLamp(half y,half x,half facing,out half glow,out half burner)
{
    glow=sin(3.14159*y)*(.65+.35*facing);
    burner=saturate(1-abs(y-.43)*2.29-abs(x-.5)*1.05);
    half3 lens=lerp(half3(1.27,.226,.006),half3(3.94,1.38,.171),glow*glow);
    return lens+half3(4.71,3.25,1.94)*burner*burner;
}
#endif
