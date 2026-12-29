Shader "Hidden/PirateGame/PauseDrawing"
{
    Properties { _MainTex ("Scene", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Marks, _Hatches;
        float4 _MainTex_TexelSize;
        float4 _Timing; // pause: elapsed, drawing, drying, desaturation. Title: choices, heading lead.
        float _WindowPaperGain; // Set only by the native frame bake.
        float2 _PaperFade; // start and end times in seconds from opening
        sampler2D _BlitTexture, _Page;
        float4 _Lift; // page scale, return progress and current width in paper units
        sampler2D _Letters;
        float4 _InkRect[11], _InkSample[11];
        float4 _Quill; // atlas texel size, pen start and absorption time
        float4 _Hover, _LeafCenters;
        float _HeaderY, _Retreat, _BackHover, _Turn, _ListProgress, _Settings, _BackgroundTurn;
        float2 _TitleFade; // shore and lettering
        float2 _Arrival; // seconds on deck, live camera contribution
        float2 _Waiting;
        float _CancelCenter, _LabelInset;
        sampler2D _Keys;
        float4 _Sheet; // texel size, rows per column, total entries
        float4 _KeyColumns; // left and right column origins, shared extent
        float4 _KeySample[128]; // left edge, baseline, ink width, scale

        float4 _OptionLayout, _PairLayout; // top, pitch, group gap, section break
        float _OptionRows;
        float4 _Thumb[18]; // diamond centres in the pen atlas
        float4 _OptionState[18]; // thumb index, check progress, hover, signed scale (negative disables)
        float2 _Track; // thumb centres at the two stops
        float4 _SliderState[18]; // position (-1 for other rows), settling edge, reading, units

        // Inverse depth varies linearly on a plane. Its second differences
        // pick out the direction of maximum bend on a curved surface.
        sampler2D _Depth, _World;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _Paper, _Lens;
        float _Variation;
        float4 _Drops[3];
        sampler2D _Density;
        float4 _Pivot[4], _Bore[4];

        float eyeDepth(float2 uv, bool live = false)
        {
            if (live) return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0)));
            float raw = tex2Dlod(_Depth, float4(uv,0,0)).r;
            #if defined(UNITY_REVERSED_Z)
                raw = 1 - raw;
            #endif
            // Recover the shape of the grip from its reserved depth range.
            // Fit two metres of hands and barrel ahead of the near plane,
            // preserving depth ratios for contours and curved hatching.
            if (raw < _Lens.z)
            {
                float grip = _Lens.x * _Lens.z / max(_Lens.z - raw, .000001);
                return _Lens.x * saturate(grip / 2);
            }
            return (_Lens.x*_Lens.y) / lerp(_Lens.y,_Lens.x,raw);
        }

        float relief(float2 uv, float z)
        {
            return _Paper.z*(1-z/eyeDepth(uv));
        }

        // Accentuate the nearer side of a silhouette, even for a pale sail
        // against a pale sky. Keep the sea's distant ripples in lighter ink.
        float silhouette(float2 uv, float2 d, bool live = false)
        {
            float z = eyeDepth(uv,live);
            float2 dx = float2(d.x,0), dy = float2(0,d.y);
            float4 farSide = float4(eyeDepth(uv-dx,live),eyeDepth(uv+dx,live),
                                   eyeDepth(uv-dy,live),eyeDepth(uv+dy,live));
            float4 edge = smoothstep(.026,.18,1-z/farSide);
            return saturate(dot(edge,float4(.61,.61,.61,.61)))*(1-smoothstep(48,105,z));
        }

        float hash(float2 p)
        {
            float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
            q += dot(q, q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                        lerp(hash(i+float2(0,1)),hash(i+1),f.x), f.y);
        }

        float3 tone(sampler2D source, float2 uv)
        {
            // Work in perceptual space to keep detail in the dark timbers and iron.
            return sqrt(max(0,tex2D(source, uv).rgb));
        }

        // The depression on the dark side of an edge gives one nib mark, even on a rope.
        float contour(sampler2D source, float2 uv, float2 d, float3 center, out float contrast)
        {
            float3 l = tone(source,uv - float2(d.x,0)), r = tone(source,uv + float2(d.x,0));
            float3 b = tone(source,uv - float2(0,d.y)), t = tone(source,uv + float2(0,d.y));
            float3 diff = (l+r+t+b)*.25 - center;
            float3 slope = sqrt((r-l)*(r-l)+(t-b)*(t-b));
            contrast = length(slope) + length(diff);
            // Retain boundaries between two colors of similar brightness.
            return dot(max(diff + .15*slope, 0), float3(.33,.42,.25));
        }

        // Alpha is the fraction of each neighbourhood occupied by edges.
        // The RGB channels retain the larger shapes as fine details average out.
        float4 Detail(v2f_img i) : SV_Target
        {
            float3 c = tone(_MainTex,i.uv);
            float contrast;
            contour(_MainTex,i.uv,1/_Paper.xy,c,contrast);
            return float4(c,smoothstep(.075,.32,contrast));
        }

        float keepDetail(float2 uv, float accent)
        {
            float density = tex2Dlod(_Density,float4(uv,0,3.68)).a;
            float2 dx = float2(3.15/_Paper.x,0), dy = float2(0,3.15/_Paper.y);
            float3 x = tex2Dlod(_Density,float4(uv+dx,0,2)).rgb - tex2Dlod(_Density,float4(uv-dx,0,2)).rgb;
            float3 y = tex2Dlod(_Density,float4(uv+dy,0,2)).rgb - tex2Dlod(_Density,float4(uv-dy,0,2)).rgb;
            float scaleContrast = sqrt(dot(x,x)+dot(y,y));
            float crowded = smoothstep(.16,.42,density);
            float broad = smoothstep(.183,.415,scaleContrast);
            return lerp(1,max(broad,accent),crowded);
        }

        // A split drop with satellite beads. Only a few places on the sheet catch a blot.
        float drop(float2 p, float size, float tooth)
        {
            float2 q = p / size;
            float angle = _Variation + size*2.3;
            q = float2(q.x*cos(angle)-q.y*sin(angle), q.y*cos(angle)+q.x*sin(angle));
            float radius = .87 + .34*noise(q*2.6) + .14*tooth;
            float d = length(q) - radius;
            float stain = 1-smoothstep(-.24,.08,d);
            float satellite = length(q-float2(1.34,-1.79)) + .1*tooth;
            stain += .86*(1-smoothstep(.19,.35,satellite));
            stain += .72*(1-smoothstep(.11,.23,length(q-float2(-2.66,.93))));
            float2 cell = floor(q*1.55)+size;
            float2 blob = frac(q*1.55)-.5 + .43*(float2(hash(cell+6),hash(cell+31))-.5);
            float beads = 1-smoothstep(.07, .33, length(blob));
            float chance = smoothstep(.77,.99,hash(cell))*saturate(1-d*.14);
            return saturate(.93*stain + beads*chance + .14*exp(-abs(d)*2));
        }

        // A short head start in the upper left. The whole scene loses color
        // together, independently of the order in which the pen finds edges.
        float direction(float2 pos) { return dot(pos,float2(.67,.33)); }

        float desaturate(float2 pos)
        {
            return smoothstep(0,.82,_Timing.x/_Timing.w-.18*direction(pos));
        }

        // All pen work starts from the upper left. Keep local changes in pace
        // small near the first marks so distant strokes cannot jump ahead.
        float strokeOrder(float2 pos)
        {
            float2 p = pos*_Paper.xy;
            float travel = length(pos*float2(.75,.66));
            float variation = .15*(noise(p*.006+_Variation)-.5)
                            + .065*(noise(p*.017-_Variation)-.5);
            return saturate(travel + variation*smoothstep(.12,.52,travel));
        }

        float sheetGrain(float2 pos, float2 p, float speck, float tooth, float fibres, float cloud, float fleck, float2 drift, float2 shake)
        {
            float2 rim = min(pos,1-pos)*_Paper.xy;
            float edge = min(rim.x,rim.y) + 6*fleck + 8*drift.x;
            float age = .064*exp(-max(0,edge)*.024) + .054*exp(-abs(edge)*.21);
            float paper = .972 + .038*cloud + .026*fleck + .032*tooth +
                          .036*speck + .023*fibres + .023*drift.y - age;
            paper -= .045*smoothstep(.81,.96,noise(p*.043) + .20*tooth);

            // Short rag fibres, flecks in the pulp and a few broad, uneven
            // bands of absorbed moisture. A darker tide line dries at the edge.
            float2 rag = p + 2.4*drift + .6*shake;
            float grain = noise(rag*float2(.074,1.26));
            float fibre = noise(float2(dot(rag,float2(.062,.025)),dot(rag,float2(-.39,.95))));
            paper += .036*(grain-.5) + .032*(fibre-.5);
            paper -= .057*smoothstep(.79,.97,grain + .21*tooth);
            paper += .045*smoothstep(.78,.97,fibre - .26*tooth);
            float2 stainUV = (p+24*drift+75*cloud)/322 + float2(7.25,3.86);
            float tide = noise(stainUV) + .16*noise(stainUV*3.2) + .044*fleck + .019*tooth;
            paper -= .049*smoothstep(.50,.89,tide) + .021*exp(-abs(tide-.72)*42);
            paper += .019*(1-smoothstep(.23,.52,tide));

            return paper;
        }

        float3 parchment(float grain)
        {
            return lerp(float3(.956,.898,.803),float3(.666,.462,.264),saturate((1-grain)*2.9));
        }

        // Cache contour, shading, paper and stroke order separately. All texture is
        // anchored to the page, so the grain and line placement never crawl.
        float4 Study(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            float2 pos = float2(uv.x, 1-uv.y);
            float2 size = _MainTex_TexelSize.zw;
            float2 p = pos*_Paper.xy;
            float2 unit = 1/_Paper.xy;
            float speck = hash(floor(pos*size))-.5;
            float tooth = noise(p*.68)-.5;
            float fibres = noise(p*float2(.12,1.7))-.5;
            float cloud = noise(p*.009)-.5;
            float fleck = noise(p*.23)-.5;
            float2 drift = float2(noise(p*.024),noise(p*.028+43))-.5;
            float2 shake = float2(noise(p*.17),noise(p*.15+71))-.5;
            float2 nib = uv + unit*(drift*1.35 + shake*.40 + .13*tooth);
            float outer = silhouette(uv, max(.73*unit,.85/size));
            float3 sampleColor = tone(_MainTex,nib);
            float value = dot(sampleColor, float3(.28,.57,.15));
            float2 fine = max(.85*unit, .88/size);
            float closeContrast, farContrast, ignored;
            float narrow = contour(_MainTex,nib, fine, sampleColor, closeContrast);
            float broad = contour(_MainTex,nib, 2.0*unit, sampleColor, farContrast);
            // Require a visible edge too, so depth alone cannot draw through water.
            outer *= smoothstep(.043,.155,max(closeContrast,farContrast));
            float pressure = .76 + .31*fleck + .21*tooth + .52*drift.y + .22*cloud;
            float ink = (smoothstep(.006,.141,narrow)*.69 + smoothstep(.013,.175,broad)*.25)*pressure;

            // A light searching stroke occasionally runs alongside the finished one.
            float2 ghost = nib + unit*(7.1*drift.yx + 1.2*shake);
            ink += .25*(1-outer)*smoothstep(.009,.113,contour(_MainTex,ghost, fine, tone(_MainTex,ghost), ignored)) *
                   smoothstep(.32,.72,noise(p*.017+22));
            float accent = smoothstep(.72,.91,noise(p*.062+_Variation));
            float keep = keepDetail(nib,accent);
            ink *= keep * smoothstep(.009,.037,max(narrow,broad));
            ink = max(ink, outer*(.71 + pressure*.22)*lerp(.55,1,keep));
            [unroll] for (int j=0;j<3;j++)
                ink = max(ink, drop(p - _Paper.xy*_Drops[j].xy, _Drops[j].z, tooth));

            float shade = 1-smoothstep(.055,.62,value);
            float shadow = shade*(.126 + .094*fleck + .058*speck + .104*cloud);

            float paper = sheetGrain(pos,p,speck,tooth,fibres,cloud,fleck,drift,shake);

            // Trace the silhouettes first, with the smaller interior details behind.
            float order = .91*strokeOrder(pos) + .06 - .125*outer;
            return saturate(float4(ink, shadow, paper, order));
        }

        // Use the same even lift and return for the captured deck and
        // moving shore. Fine outer fibres lift before the core loses opacity.
        float sheetLift() { return smoothstep(0,.74,_BackgroundTurn); }
        float sheetOpacity() { return 1-smoothstep(.10,.88,_BackgroundTurn); }

        // Plus darker in display space. Remove the pigment's channel deficits
        // from the actual stock. Cap the subtraction at the fully inked colour
        // so fading an existing brown mark never crushes its darkest channel.
        float3 paperInk(float3 stock, float3 pigment, float amount)
        {
            return max(min(stock,pigment), stock - (1-pigment)*saturate(amount));
        }

        float3 penInk(float3 background, float3 pigment, float amount)
        {
            if (amount <= 0) return background;
            float3 stock = LinearToGammaSpace(background);
            return GammaToLinearSpace(paperInk(stock,stock*pigment,amount));
        }

        float4 Develop(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            float4 marks = tex2D(_Marks,uv);
            float2 pos = float2(uv.x,1-uv.y);
            // Let the leading contours build as color drains. Paper opacity
            // never gates the pen, even when the scene is still pure gray.
            float local = _Timing.x - marks.a*_Timing.y;
            float dry = .38*smoothstep(.012,.46,local) + .62*smoothstep(.04,_Timing.z,local);
            float stroke = smoothstep(-.105,.055,local);
            float wet = 1-sheetLift();
            float2 spread = (.40 + dry*1.06)*lerp(.52,1,wet)/_Paper.xy;
            float2 other = float2(-spread.x,spread.y);
            float wick = tex2D(_Marks,uv+spread).r + tex2D(_Marks,uv-spread).r +
                         tex2D(_Marks,uv+other).r + tex2D(_Marks,uv-other).r;
            float bleed = wick*.25*dry*saturate(2.35-2*marks.b);
            float wash = smoothstep(_PaperFade.x,_PaperFade.y,_Timing.x);
            float pressure = lerp(.21*smoothstep(-.22,-.06,local),.78+.16*dry,stroke);
            float shade = marks.g*lerp(.42*wash,1,smoothstep(.03,.25,local));
            float2 hatch = tex2D(_Hatches,uv).rg;
            float age = _Timing.x - _Timing.y*hatch.g/max(hatch.r,.0001);
            float pen = smoothstep(-.06,.04,age)*(.79+.21*smoothstep(.03,_Timing.z,age));
            // Only the pigment recedes. Keep the original grain, stains
            // and nib marks registered with the paused camera.
            float ink = marks.r*pressure + bleed*.42*wet +
                        saturate(shade+hatch.r*pen*lerp(.52,1,wet));
            wash = max(wash,smoothstep(0,.35,_BackgroundTurn));
            ink *= smoothstep(0,.22,_Timing.x)*sheetOpacity();
            // Lay the ink over the grayscale exposure at full strength. Only
            // the surface beneath the marks fades from the scene to the paper.
            float3 paper = parchment(marks.b);
            if (wash < 1)
            {
                float3 scene = tex2D(_MainTex,uv).rgb;
                float gray = dot(scene,float3(.28,.57,.15));
                // Ease up the darkest grays as the pen arrives. This keeps
                // black ink legible on dark rigging before the paper appears.
                gray = lerp(gray,1,.095*smoothstep(0,.72,_Timing.x));
                scene = lerp(scene,gray,desaturate(pos));
                if (wash == 0 && ink == 0) return float4(scene,1);
                paper = lerp(LinearToGammaSpace(scene),paper,wash);
            }
            return float4(GammaToLinearSpace(paperInk(paper,float3(.123,.087,.069),ink)),1);
        }

        v2f_img FullScreen(uint id : SV_VertexID)
        {
            v2f_img o;
            o.uv = float2((id << 1) & 2, id & 2);
            o.pos = float4(o.uv*2-1,0,1);
            #if UNITY_UV_STARTS_AT_TOP
                o.uv.y = 1-o.uv.y;
            #endif
            return o;
        }

        // The two channels are coverage and the time the nib first reached
        // the fibre. Filter both before dividing, so thin joins write in order.
        float3 deposit(float2 at, float2 dx, float2 dy, float clock)
        {
            float2 mark = tex2Dgrad(_Letters,at,dx,dy).rg;
            float touch = mark.g/max(mark.r,.0001);
            float age = clock - touch;
            // A fine first touch gains opacity while the nib moves on. Nearby
            // fibres fill next, followed by the slower spread through the paper.
            float3 stain = smoothstep(float3(0,.05,.17),float3(.28,.72,_Quill.w-touch),age);
            stain.x = lerp(stain.x,smoothstep(0,.105,age),.24);
            return mark.r * stain;
        }

        // Short gestures still pass through the full settling curve. Spend
        // most of the gesture tracing the nib, then let the edges catch up.
        float gestureClock(float progress)
        {
            return 1.32*progress + (_Quill.w-1.32)*smoothstep(.68,1,progress);
        }

        // Each neighbour carries its own pen time so a stroke cannot bleed
        // into a nearby loop before it has been written.
        float3 keyDeposit(float2 at, float2 dx, float2 dy, float2 timing)
        {
            float2 mark = tex2Dgrad(_Keys,at,dx,dy).rg;
            float path = mark.g / max(mark.r,.0001);
            float touch = timing.x + .12 * path;
            float age = _ListProgress - touch;
            float edge = saturate((age-.09)/(1-touch-.09));
            float3 stain = float3(smoothstep(0,.083,age),smoothstep(.018,.31,age),edge*edge);
            // An individual check has a second, reversible pen clock. The
            // tip travels first. Absorption continues after the pen lifts.
            if (timing.y < 1)
            {
                float local = timing.y - .32*path;
                stain = min(stain, smoothstep(float3(0,.025,.08), float3(.08,.43,1-.32*path), local));
            }
            return mark.r * stain;
        }

        float3 rowInk(float3 paper, float2 p, float2 stepX, float2 stepY, float2 uv,
                      float2 scale, float2 timing, float wet, bool strong, float opacity)
        {
            float2 dx = stepX*scale, dy = stepY*scale;
            float3 core = keyDeposit(uv,dx,dy,timing);
            float fibre = noise(p*float2(.8,2.4));
            float pulp = noise(p*.52+13);
            // Draw from two distances along the paper grain. Sampling the
            // same stroke at both radii keeps counters open as the ink grows.
            float2 wick = scale * float2(.50+.36*pulp,.40+.32*fibre);
            float2 across = float2(wick.x,-wick.y);
            float nearInk = .25*(keyDeposit(uv+wick,dx,dy,timing).y + keyDeposit(uv-wick,dx,dy,timing).y
                               + keyDeposit(uv+across,dx,dy,timing).y + keyDeposit(uv-across,dx,dy,timing).y);
            float2 edge = scale * float2(1.15+.67*pulp,.96+.54*fibre);
            float farInk = .25*(keyDeposit(uv+float2(edge.x,0),dx,dy,timing).z + keyDeposit(uv-float2(edge.x,0),dx,dy,timing).z
                              + keyDeposit(uv+float2(0,edge.y),dx,dy,timing).z + keyDeposit(uv-float2(0,edge.y),dx,dy,timing).z);
            float load = core.x*(.77+.16*fibre) + .17*core.y + 1.03*nearInk + (.55+.48*pulp)*farInk;
            // Hover feeds the edges of the stroke without adding a light halo.
            float bloom = smoothstep(0,1,wet);
            if (bloom > 0)
            {
                float2 reach = scale * (1.12 + bloom*(.54 + .44*pulp));
                float2 diagonal = reach*float2(.71,-.71);
                float2 tangent = reach*.71;
                float spread = keyDeposit(uv+diagonal,dx,dy,timing).x + keyDeposit(uv-diagonal,dx,dy,timing).x
                             + keyDeposit(uv+tangent,dx,dy,timing).x + keyDeposit(uv-tangent,dx,dy,timing).x;
                load += bloom*(.68*nearInk + .84*farInk + .14*spread);
            }
            if (load < .001) return paper;
            float3 ink = !strong ? float3(.235,.15,.09) : float3(.15,.09,.048);
            ink *= .78 + .25*pulp + .19*fibre;
            return penInk(paper,ink,saturate(load)*opacity);
        }

        // Draw the moving nib at its true position. The region between it
        // and the previous wet edge gains weight as ink soaks into the page.
        float3 sliderInk(float3 paper, float2 p, float2 stepX, float2 stepY, float2 at,
                         float4 slider, int thumb, float start, float wet, float opacity)
        {
            float span = _Track.y-_Track.x;
            float u = (at.x-_Track.x)/span;
            float dx = (u-slider.x)*span;
            float y = at.y;
            if (abs(y) > 18) return paper;
            float age = _ListProgress - start - .11*saturate(u);
            float written = smoothstep(0,.09,age);
            float settled = smoothstep(.02,.36,age);
            float fresh = saturate(abs(slider.x-slider.y)*span/14);
            float tail = abs((u-slider.y)*span);
            float wake = fresh * (1-smoothstep(0,12,abs(dx)+tail-abs(slider.x-slider.y)*span));
            float pulp = noise(p*.48+8);
            float grain = noise(p*float2(.82,2.4));
            // A slightly uneven pass, tapering at the free ends. Keep the
            // thick shoulder continuous right up to the diamond's left point.
            bool filled = dx < 0;
            float a = filled ? _Track.x : _Track.x+span*slider.x+24;
            float b = filled ? _Track.x+span*slider.x-14 : _Track.y;
            if (b > a && at.x >= a-2 && at.x <= b+2 && abs(y)<6)
            {
                float drift = (noise(float2(.035*p.x,at.y-p.y))-.5)*.92 + .38*(pulp-.5);
                float taper = smoothstep(0,16,filled ? at.x-a : b-at.x);
                float width = filled ? (1.14+.48*settled+.22*wet) : .64;
                width *= (.66+.34*taper)*(.86+.26*grain);
                float d = length(float2(max(max(a-at.x,at.x-b),0),y+drift));
                float aa = max(.38,.52*length(float2(stepX.y,stepY.y)));
                float ink = 1-smoothstep(width-aa,width+aa,d);
                float wick = 1-smoothstep(width,width+1.25+pulp,d);
                float density = ink*(.84+.13*grain-.37*wake) + wick*settled*(.17+.22*wet);
                float strength = saturate(density)*written*(filled ? .94 : .46);
                paper = penInk(paper,float3(.19,.12,.065),strength*opacity);
            }
            if (dx < -20 || dx > 17) return paper;
            float2 scale = _Sheet.xy*float2(3.5,-3.5);
            float2 uv = _Thumb[thumb].xy*_Sheet.xy + float2(dx,y)*scale;
            return rowInk(paper,p,stepX,stepY,uv,scale,float2(start+.11*slider.x,1-.38*fresh),wet,true,opacity);
        }

        // Reuse the handwritten digits in the pen atlas. Give suffixes
        // their own cell, including the single-word unlimited setting.
        int reading(float4 slider, float x, inout float left)
        {
            uint number = uint(slider.z);
            if (slider.w == 2 && number == 0) return 13;
            int digits = number >= 100 ? 3 : number >= 10 ? 2 : 1;
            int place = clamp(int(floor((x-left+2)/21)),0,digits);
            left += place*21;
            if (place == digits) return 10+int(slider.w);
            uint divisor = digits-place == 3 ? 100u : digits-place == 2 ? 10u : 1u;
            return int((number/divisor)%10u);
        }

        float3 sheetList(float3 paper, float2 p, float2 stepX, float2 stepY)
        {
            float extent = _KeyColumns.z;
            float width = _KeyColumns.w;
            int column = p.x >= width*.5 ? 1 : 0;
            float x = p.x - (column == 0 ? _KeyColumns.x : _KeyColumns.y);
            if (x < -4 || x > extent+4) return paper;

            // One pen front spans both columns, even across the gutter.
            float2 page = saturate(float2((p.x-_KeyColumns.x)/(width-2*_KeyColumns.x),
                                          (p.y-127)/731));
            float order = lerp(dot(page,float2(.49,.51)),strokeOrder(page),.42);
            float start = .038 + .45*order;
            if (_ListProgress <= start) return paper;

            float4 sampleBox = 0;
            float left = 0, sy = 1, sx = 1, baseline = 0;
            float wet = 0, opacity = 1, localTime = 1;
            bool strong = false;
            if (_Settings > .5)
            {
                float pitch = _OptionLayout.y;
                float y = p.y-_OptionLayout.x;
                float gap = y >= _OptionLayout.w*pitch ? _OptionLayout.z : 0;
                int row = int(floor((y-gap)/pitch));
                if (row < 0 || row >= _OptionRows || (gap > 0 && row < _OptionLayout.w)) return paper;
                int index = row + column*int(_OptionRows);
                float4 state = _OptionState[index];
                if (state.w == 0) return paper;
                opacity = state.w < 0 ? .30 : 1;
                state.w = abs(state.w);
                int first = 4*int(_Sheet.z);
                float centre = _OptionLayout.x + (row+.5)*pitch + gap;
                wet = state.z;
                strong = state.w > 1;
                int symbols = first+int(2*_OptionRows);
                float4 slider = _SliderState[index];
                if (slider.x >= 0 && x >= _Track.x-21)
                {
                    return sliderInk(paper,p,stepX,stepY,float2(x,p.y-centre),slider,int(state.x),start,wet,opacity);
                }
                if (x < _LabelInset-3 && state.y >= 0)
                {
                    // Seat the outline on the caption's baseline. Ascenders
                    // and descenders don't move the box or its check.
                    float2 local = float2(x+4, p.y-(centre+9)+35);
                    if (any(local < 0) || any(local >= 40)) return paper;
                    float2 scale = _Sheet.xy * float2(3.2,-3.2);
                    float2 uv = (_KeySample[symbols].xy+float2(0,128))*_Sheet.xy + local*scale;
                    float3 box = rowInk(paper,p,stepX,stepY,uv,scale,float2(start,1),wet,false,.70*opacity);
                    if (state.y > 0)
                    {
                        uv.x += 128*_Sheet.x;
                        box = rowInk(box,p,stepX,stepY,uv,scale,float2(start+.075,state.y),wet,true,opacity);
                    }
                    return box;
                }
                sampleBox = _KeySample[first+index];
                // Headings start at the box edge. Every field, including a
                // reading that replaces a caption, reserves the same gutter.
                left = strong ? 0 : _LabelInset;
                float room = extent - left - 4;
                if (slider.x >= 0)
                {
                    // A single pen owns the caption. Lift the name before
                    // depositing its reading, then reverse on pointer exit.
                    localTime = abs(2*wet-1);
                    if (wet > .5)
                    {
                        int glyph = reading(slider,x,left);
                        sampleBox = _KeySample[symbols+1+glyph];
                        strong = true;
                    }
                    else room = _Track.x-left-30;
                    wet = 0;
                }
                sy = sampleBox.w*state.w;
                sx = min(sy,room/sampleBox.z);
                baseline = centre + 9*state.w;
            }
            else
            {
                float pitch = _PairLayout.y;
                int row = int(floor((p.y-_PairLayout.x)/pitch));
                if (row < 0 || row >= _Sheet.z || row + column*_Sheet.z >= _Sheet.w) return paper;
                int side = x >= extent*.55 ? 1 : 0;
                sampleBox = _KeySample[row*4+column*2+side];
                float rowScale = min(1,pitch/43);
                sy = sampleBox.w * rowScale;
                sx = min(sy,(extent*(side == 0 ? .55 : .45)-10)/sampleBox.z);
                left = side == 0 ? 0 : extent-sampleBox.z*sx;
                baseline = _PairLayout.x+row*pitch+29*rowScale;
                strong = side != 0;
            }
            float2 local = float2(x-left,p.y-baseline);
            if (local.x < -3 || local.x > sampleBox.z*sx+3 || local.y < -70*sy || local.y > 54*sy) return paper;
            float2 scale = _Sheet.xy/float2(sx,-sy);
            float2 uv = _Sheet.xy * sampleBox.xy + local*scale;
            return rowInk(paper,p,stepX,stepY,uv,scale,float2(start,localTime),wet,strong,opacity);
        }

        float3 writeLabel(float3 background, float2 p, float2 stepX, float2 stepY, int row, int mark,
                          bool header, float clock, float wet, float opacity)
        {
            [branch] if (clock <= 0 || opacity <= 0) return background;
            float4 rect = _InkRect[mark];
            if (mark == 4)
            {
                float centre = row == 10 ? _CancelCenter : _LeafCenters[min(3,row)];
                rect.y = _InkRect[row].y + centre - .5*rect.w;
            }
            if (header && mark == 2) rect.y = _HeaderY;
            float2 local = p - rect.xy;
            [branch] if (any(local < -8) || any(local > rect.zw + 8)) return background;

            float4 mapping = _InkSample[mark];
            float2 scale = mapping.zw * _Quill.xy;
            float2 dx = stepX*scale, dy = stepY*scale;
            float tooth = noise(p*1.6);
            float pulp = noise(p*.52+13);
            float fibres = noise(p*float2(.38,2.3)+9);
            float2 rough = float2(tooth-.5, fibres-.5)*.48 + (pulp-.5)*.32;
            float2 at = mapping.xy*_Quill.xy + (local+rough)*scale;
            float3 core = deposit(at,dx,dy,clock);
            // Deposit a fine line, then let the ink reach nearby fibres first
            // and the more distant, irregular edges of the stain last.
            float2 wick = scale*(.48+.50*pulp);
            float2 across = float2(wick.x,-wick.y);
            float nearInk = .25*(deposit(at+wick,dx,dy,clock).y + deposit(at-wick,dx,dy,clock).y
                          + deposit(at+across,dx,dy,clock).y + deposit(at-across,dx,dy,clock).y);
            float2 edge = scale*float2(1.32+.94*pulp,1.12+.78*fibres);
            float farInk = .25*(deposit(at+float2(edge.x,0),dx,dy,clock).z + deposit(at-float2(edge.x,0),dx,dy,clock).z
                         + deposit(at+float2(0,edge.y),dx,dy,clock).z + deposit(at-float2(0,edge.y),dx,dy,clock).z);
            float bleed = core.y*.12 + nearInk*1.28 + farInk*(.58+.68*tooth);
            // Additional ink follows the grain outwards. Use the original
            // nib's coverage so it can also bleed during the first pen pass.
            float bloom = smoothstep(0,1,wet);
            [branch] if (bloom > 0)
            {
                float2 reach = scale * (1.10 + bloom*(.60 + .54*pulp));
                float2 tangent = float2(reach.x,-reach.y)*.72;
                float2 diagonal = reach*.72;
                float wickOut = deposit(at+diagonal,dx,dy,clock).x + deposit(at-diagonal,dx,dy,clock).x
                              + deposit(at+tangent,dx,dy,clock).x + deposit(at-tangent,dx,dy,clock).x;
                float rim = deposit(at+float2(reach.x,0),dx,dy,clock).x + deposit(at-float2(reach.x,0),dx,dy,clock).x
                          + deposit(at+float2(0,reach.y),dx,dy,clock).x + deposit(at-float2(0,reach.y),dx,dy,clock).x;
                bleed += .43 * bloom * (.16 + .21*fibres) * (wickOut + rim + nearInk);
            }
            // Reduce the spread, keeping the original pen weight under it.
            float load = core.x*1.1 + .75*bleed;
            if (load < .001) return background;
            float gap = smoothstep(.71,.93,tooth*.62+fibres*.38);
            float strength = saturate(load) * (.96 - gap*.35 - .11*(1-fibres) + .035*bloom);
            float3 ink = float3(.174,.094,.044) * (.71 + .46*pulp + .42*tooth) * (1-.23*bloom);
            // Ink absorbs light directly from the current frame, even before
            // the paper appears. Neither the nib nor its edges can brighten it.
            return penInk(background,ink,strength*opacity);
        }

        // The title and pause views both write the same page over their
        // own paper. Bring the heading back at its new position stroke by stroke.
        float3 sheetInk(float3 background, float2 p, float2 stepX, float2 stepY)
        {
            if (_ListProgress > .038 && p.y >= min(_PairLayout.x,_OptionLayout.x))
                background = sheetList(background,p,stepX,stepY);
            if (_Turn > 0 && p.y < _HeaderY+76)
            {
                float2 at = p;
                at.x += 70 - _KeyColumns.x;
                bool arrow = at.x < 65;
                int mark = arrow ? 5 : (_Settings > .5 ? 6 : 2);
                float draw = arrow ? smoothstep(.22,.85,_Turn) : smoothstep(.25,1,_Turn);
                background = writeLabel(background,at,stepX,stepY,2,mark,true,gestureClock(draw),_BackHover,1);
            }
            return background;
        }

        float3 menuInk(float3 background, float2 p, float2 stepX, float2 stepY, bool title)
        {
            bool heading = title && p.y < 220;
            float clock = _Timing.x - _Quill.z;
            if (heading) clock = min(_Quill.w,clock + _Timing.y);
            float retreat = _Retreat;
            if (retreat <= 0 || clock <= 0) return background;
            float menu = smoothstep(0,.75,retreat);
            if (title) menu *= 1-_TitleFade.y;
            clock = min(clock,gestureClock(retreat));
            int row = p.y < _InkRect[1].y-(title ? 3 : 8) ? 0 : p.y < _InkRect[2].y-6 ? 1 :
                      p.y < _InkRect[3].y-(title ? 3 : 6) ? 2 : 3;
            if (p.x > _InkRect[row].x + _InkRect[row].z + 8) return background;
            float wet = heading ? 0 : _Hover[row];
            int mark = heading ? 7 : p.x < _InkRect[row].x-5 ? 4 : row;
            if (mark == 4) clock = min(clock,gestureClock(smoothstep(0,1,wet)));
            return writeLabel(background,p,stepX,stepY,row,mark,false,clock,wet,menu);
        }

        float3 lettering(float3 background, float2 uv)
        {
            float2 p = float2(uv.x*_Lift.w, (1-uv.y)*_Paper.y);
            background = sheetInk(background,p,ddx(p),ddy(p));
            return menuInk(background,p,ddx(p),ddy(p),false);
        }

        // Render the drifting Windward view directly. Paper grain stays in
        // screen space while the pen tracks the live water and ridgelines.
        float3 shoreTone(float2 uv)
        {
            return sqrt(max(0,tex2D(_BlitTexture,uv).rgb));
        }

        // The lettering can finish lifting while the camera is already on deck.
        float3 titleInk(float3 page, float2 p, float2 stepX, float2 stepY)
        {
            if (_TitleFade.y < 1)
                page = menuInk(page,p,stepX,stepY,true);
            if (_Waiting.x > 0)
            {
                int row = p.y < 220 ? 7 : p.y < _InkRect[9].y-3 ? 8 : p.y < 680 ? 9 : 10;
                float wet = row == 10 ? _Waiting.y : 0;
                int mark = row == 10 && p.x < _InkRect[row].x-5 ? 4 : row;
                float clock = gestureClock(mark == 4 ? min(_Waiting.x,smoothstep(0,1,wet)) : _Waiting.x);
                page = writeLabel(page,p,stepX,stepY,row,mark,false,clock,wet,1);
            }
            return page;
        }

        float4 TitlePage(v2f_img i) : SV_Target
        {
            float2 pos = float2(i.uv.x,1-i.uv.y);
            float2 p = pos*_Paper.xy;
            float2 stepX = ddx(p), stepY = ddy(p);
            float speck = hash(floor(i.pos.xy))-.5;
            float tooth = noise(p*.68)-.5;
            float fibres = noise(p*float2(.12,1.7))-.5;
            float cloud = noise(p*.009)-.5;
            float fleck = noise(p*.23)-.5;
            float2 drift = float2(noise(p*.024),noise(p*.028+43))-.5;
            float2 shake = float2(noise(p*.17),noise(p*.15+71))-.5;
            float grain = sheetGrain(pos,p,speck,tooth,fibres,cloud,fleck,drift,shake);
            float3 paper = parchment(grain);
            if (_WindowPaperGain > 0)
                return float4(GammaToLinearSpace(paper) * _WindowPaperGain, 1);
            float2 unit = 1/_Paper.xy;
            float2 nib = i.uv + unit*(drift*1.5 + .4*fleck + .2*tooth);
            float3 c = shoreTone(nib);
            float lifted = sheetLift();
            float opacity = sheetOpacity();
            float radius = 1-lifted*(.48+.16*fleck+.11*tooth);
            float2 dx = float2(unit.x*radius,0), dy = float2(0,unit.y*radius);
            float3 l = shoreTone(nib-dx), r = shoreTone(nib+dx);
            float3 b = shoreTone(nib-dy), t = shoreTone(nib+dy);
            float3 weight = float3(.28,.57,.15);
            float value = dot(c,weight);
            float2 gradient = float2(dot(r-l,weight),dot(t-b,weight));
            float contrast = length(gradient);
            float fine = dot(.25*(l+r+t+b)-c,weight);
            float3 broad = .25*(shoreTone(nib+dx*3)+shoreTone(nib-dx*3)
                               +shoreTone(nib+dy*3)+shoreTone(nib-dy*3));
            float wash = dot(broad,weight);
            float shore = smoothstep(.18,.48,contrast+.6*length(c-broad));
            float water = smoothstep(.42,.72,c.b-c.r)*smoothstep(.41,.46,pos.y);
            float toothMark = .90+.31*tooth+.26*fleck+.36*drift.y;
            float contourInk = smoothstep(.006,.07,fine+.23*contrast);
            float accent = smoothstep(.35,.74,noise(p*float2(.022,.075)));
            float landInk = .66*contourInk+.26*smoothstep(.01,.11,wash-value);
            float dark = 1-smoothstep(.27,.7,wash);
            // Broken, tapered strokes shade only the steep, darker faces.
            float hatch = p.x*.74 + p.y*.81 + 11*noise(p*.011) + 3*drift.y + .38*tooth;
            float hatchInk = 1-smoothstep(.06*radius,.24*radius,abs(frac(hatch*.19)-.5));
            landInk += dark*(.08+.16*accent+.42*accent*hatchInk);
            float cloudEdge = 1-smoothstep(.002,.017,abs(c.r-.745));
            landInk += cloudEdge*(.2+accent*.48)*smoothstep(.72,.83,c.b)*smoothstep(.001,.008,contrast);
            // Lift the broad wash, retaining dark tips where the crests turn.
            float pigment = 1-c.g*c.g;
            float seaInk = .08*pigment + smoothstep(.34+.32*lifted,.96,pigment)*(.84+.37*accent);
            float beach = saturate((max(l.r,r.r)+max(t.r,b.r)-.16)*1.3);
            float ink = lerp(max(.92*shore,landInk),max(seaInk,.82*beach),water)*toothMark;
            // Let the drawing run out before the text without boxing the margin.
            float margin = smoothstep(224,600,p.x + 95*cloud + 42*drift.x);
            ink *= lerp(.055,1,margin);
            float3 page = GammaToLinearSpace(paperInk(paper,float3(.123,.087,.069),
                saturate(ink)*opacity*(1-_TitleFade.x)));
            page = sheetInk(page,p,stepX,stepY);
            return float4(titleInk(page,p,stepX,stepY),1);
        }

        // Pick up colour on both sides of a wet edge. The fibres pull a little
        // of it past the outline, independently of the sharp ink on top.
        float3 watercolour(float2 uv, float2 unit, float wet, float2 drift, float2 shake,
                           float grain, float puddle, float3 paper)
        {
            float2 at = uv + unit*(3.9*drift + 1.2*shake)*wet;
            float2 radius = unit*(1.2 + 3.5*wet)*(1 + .36*drift);
            float2 a = radius*float2(.84,.26), b = radius*float2(-.27,.72);
            float3 centre = tone(_BlitTexture,at);
            float3 inner = .25*(tone(_BlitTexture,at-a)+tone(_BlitTexture,at+a)
                              + tone(_BlitTexture,at-b)+tone(_BlitTexture,at+b));
            float3 outer = .25*(tone(_BlitTexture,at+a+b)+tone(_BlitTexture,at+a-b)
                              + tone(_BlitTexture,at-a+b)+tone(_BlitTexture,at-a-b));
            float3 pigment = .24*centre + .47*inner + .29*outer;
            float light = dot(pigment,float3(.28,.57,.15));
            pigment = saturate(lerp(light.xxx,pigment,1.25));

            // Transparent washes concentrate at the darker bank of a boundary
            // and leave fine gaps where the paper is raised.
            float bank = saturate(3*dot(outer-centre,float3(.28,.57,.15)));
            float load = wet*(.96 + .29*bank + .34*puddle + .24*grain);
            float3 ground = paper*lerp(float3(1,1,1),float3(1,1.06,1.16),wet);
            return ground * pow(lerp(float3(1,1,1),pigment,.83),load);
        }

        // Re-evaluate the two nib widths against the current camera every
        // frame, so the pen follows the rolling deck and the player's view.
        float4 LiveDeck(v2f_img i) : SV_Target
        {
            float2 pos = float2(i.uv.x,1-i.uv.y);
            float2 p = pos*_Paper.xy;
            float speck = hash(floor(i.pos.xy))-.5;
            float tooth = noise(p*.68)-.5;
            float fibres = noise(p*float2(.12,1.7))-.5;
            float cloud = noise(p*.009)-.5;
            float fleck = noise(p*.23)-.5;
            float2 drift = float2(noise(p*.024),noise(p*.028+43))-.5;
            float2 shake = float2(noise(p*.17),noise(p*.15+71))-.5;
            float3 paper = parchment(sheetGrain(pos,p,speck,tooth,fibres,cloud,fleck,drift,shake));
            float2 unit = 1/_Paper.xy;
            float2 nib = i.uv + unit*(drift*1.35 + shake*.40 + .13*tooth);
            float3 c = tone(_BlitTexture,nib);
            float narrow, broad;
            float fine = contour(_BlitTexture,nib,.88*unit,c,narrow);
            float wide = contour(_BlitTexture,nib,2*unit,c,broad);
            float accent = noise(p*.043);
            float pressure = .77+.32*fleck+.18*tooth+.48*drift.y;
            float ink = (.72*smoothstep(.007,.14,fine)+.32*smoothstep(.018,.18,wide))*pressure;
            ink *= smoothstep(.012,.085,max(narrow,broad));
            // Fine, low-contrast detail in water gets few strokes.
            float water = smoothstep(.16,.43,c.g-c.r);
            ink *= lerp(1,.23+.48*accent,water);
            // Leave open planes alone. A faint second pass of the nib finds
            // pieces of the actual contour, just inside its shadowed side.
            float3 weight = float3(.28,.57,.15);
            float value = dot(c,weight);
            float shadow = (1-smoothstep(.10,.58,value))*(1-water);
            // Retain a single fine silhouette where similarly lit surfaces meet.
            float outline = silhouette(i.uv,.8*unit,true);
            float rim = smoothstep(.025,.17,narrow)*smoothstep(.003,.044,fine);
            ink = max(ink,pressure*max(.68*rim*shadow,.86*outline));
            float2 echo = nib + unit*(float2(-2.7,2.1) + 3.1*drift.yx + .45*shake);
            float3 edge = tone(_BlitTexture,echo);
            float ignored;
            float trace = contour(_BlitTexture,echo,unit,edge,ignored);
            float retrace = smoothstep(.012,.12,trace)*smoothstep(.34,.73,noise(p*.017+22));

            // Only flick out of a deep crease towards the light. Each mark
            // lifts independently, with bare paper between runs of strokes.
            float2 slant = float2(.78,.626);
            float3 lightSide = tone(_BlitTexture,nib+unit*slant*17);
            float crease = shadow*smoothstep(.055,.34,dot(lightSide-c,weight));
            float across = dot(p,float2(.626,.78)) + 5.5*cloud + .45*drift.x;
            float along = dot(p,float2(.78,-.626));
            float lane = floor(across/5.7);
            float pressureAtTip = smoothstep(.31,.79,noise(float2(.025*along,lane+47)));
            float path = across-5.7*lane-1.1-3.5*hash(float2(lane,12))-.32*tooth;
            float flick = (1-smoothstep(0,.39+.56*pressureAtTip,abs(path)))*pressureAtTip;
            // Only the opening strokes favour the upper left. The directional
            // delay disappears before the middle of the wash.
            float travel = lerp(strokeOrder(pos),dot(pos,float2(.46,.54)),.44);
            float elapsed = _Arrival.x;
            float delay = (travel-.5)*(1-smoothstep(.176,.81,elapsed));
            float nibAge = elapsed - .068 - .419*delay + .068*drift.y + .033*fleck;
            float draw = smoothstep(0,.211,nibAge) * smoothstep(0,.195,elapsed);
            float spread = smoothstep(.059,.32,nibAge) * draw;
            ink *= draw*(.79+.21*spread);
            ink += spread*(shadow*(.083+.076*fleck+.041*speck+.27*retrace) + .54*crease*flick);

            float puddle = cloud + .51*drift.x + .19*(accent-.5);
            float grain = tooth + .54*fleck + .35*fibres;
            // Pigment arrives with the last strokes. Live detail is already
            // coming through before the wash reaches full colour.
            float wet = smoothstep(.29,.86,elapsed - .31*delay + .15*puddle);
            float3 surface = watercolour(i.uv,unit,wet,drift,shake,grain,puddle,sqrt(GammaToLinearSpace(paper)));
            float stain = saturate(ink)*(1-.34*smoothstep(.58,1.05,elapsed));
            surface = paperInk(surface,float3(.117,.084,.067),stain);

            surface = lerp(surface,tone(_BlitTexture,i.uv),_Arrival.y);
            return float4(titleInk(surface*surface,p,ddx(p),ddy(p)),1);
        }

        float4 Present(v2f_img i) : SV_Target
        {
            float2 uv = (i.uv-.5)*_Lift.xy+.5;
            return float4(lettering(tex2D(_BlitTexture,uv).rgb,i.uv),1);
        }

        float4 Lift(v2f_img i) : SV_Target
        {
            float2 uv = (i.uv-.5)*_Lift.xy+.5;
            float2 pos = float2(uv.x,1-uv.y);
            float3 page = lettering(tex2D(_Page,uv).rgb,i.uv);
            float3 live = tex2D(_BlitTexture,i.uv).rgb;
            // Retract the dark strokes as the whole live scene comes through.
            // An interrupted drain restores only the color already lost.
            float t = _Lift.z - .055*(1-direction(pos));
            float reveal = smoothstep(0,.68,t);
            float dark = (1-smoothstep(.16,.62,page.r))*smoothstep(0,.32,_Timing.x-_Timing.w);
            float release = smoothstep(0,.19,_Lift.z-.46*(1-strokeOrder(pos)));
            reveal = lerp(reveal,release,dark);
            float gray = dot(live,float3(.28,.57,.15));
            float drain = desaturate(pos)*(1-smoothstep(.37,.945,t));
            return float4(lerp(page,lerp(live,gray,drain),reveal),1);
        }
        // Each small group has its own centre, sweep and pen pressure.
        struct Fan
        {
            float4 clip : SV_POSITION;
            float2 uv : TEXCOORD0;
            float4 origin : TEXCOORD1;
            float4 axes : TEXCOORD2;
            float4 brush : TEXCOORD3;
            float3 section : TEXCOORD4;
            float start : TEXCOORD5;
        };

        Fan Place(uint vertex : SV_VertexID)
        {
            float seed = vertex/6u;
            float cols = ceil(_Paper.x/_Paper.w);
            float2 cell = float2(fmod(seed,cols),floor(seed/cols));
            float2 roll = cell + _Variation;
            float2 center = (cell + 1.64*float2(hash(roll+11), hash(roll+47))-.32)*_Paper.w;
            float2 uv = center/_Paper.xy;
            float z = eyeDepth(uv);
            float2 dx = float2(10/_Paper.x,0), dy = float2(0,10/_Paper.y);
            float l = relief(uv-dx,z), r = relief(uv+dx,z);
            float b = relief(uv-dy,z), t = relief(uv+dy,z);
            float xx = l+r, yy = b+t;
            float xy = (relief(uv+dx+dy,z)+relief(uv-dx-dy,z)
                       -relief(uv+dx-dy,z)-relief(uv-dx+dy,z))*.25;
            float random = hash(cell+5);
            float bend = length(float2(xx-yy,2*xy));
            float curve = smoothstep(.15,1.15,bend)*(1-smoothstep(8,22,bend));
            float angle = .5*atan2(2*xy,xx-yy+.0001);
            if (curve < .12) angle = -.26 + 2.68*noise(center*.005) + .30*(random-.5);
            float2 dir = float2(cos(angle),sin(angle));
            float2 axis = float2(-dir.y,dir.x);
            float2 ray = (center-.5*_Paper.xy)/_Paper.z;
            float slope = dot(axis, float2(r-l,t-b))*.05;
            // Estimate the local axis from the surface slope.
            float3 normal = float3(axis+ray*slope,slope);
            float tilt = dot(normal,float3(ray,1))/max(.35,dot(normal.xy,axis));
            float3 section = float3(axis,clamp(tilt,-1.3,1.3)*curve);
            float halfLength = lerp(15,69,hash(roll+19));

            // At a barrel use a plane through the seed perpendicular to the bore.
            // Its intersection with the depth surface follows the actual hoops.
            [unroll] for (int j=0;j<4;j++)
            {
                float3 offset = z*float3(ray,1)-_Pivot[j].xyz;
                float3 bore = _Bore[j].xyz;
                float along = dot(offset,bore);
                if (along < -.63*_Bore[j].w || along > _Bore[j].w+.04 ||
                    length(offset-along*bore) >= _Pivot[j].w) continue;
                float factor = dot(float3(ray,1),bore);
                float2 gradient = bore.xy + factor*clamp(float2(r-l,t-b)*.05,-2,2);
                float scale = max(.55,length(gradient));
                section = float3(bore.xy,factor)/scale;
                axis = normalize(gradient+float2(.001,0));
                dir = float2(axis.y,-axis.x);
                curve = 1;
                halfLength *= 1.38;
            }
            uint corner = vertex%6;
            float2 side = float2(corner==1 || corner==2 || corner==4, corner==2 || corner==4 || corner==5)*2-1;
            Fan o;
            o.uv = (center + dir*side.x*halfLength + axis*side.y*27)/_Paper.xy;
            o.clip = float4(o.uv*2-1,0,1);
            #if UNITY_UV_STARTS_AT_TOP
                o.clip.y = -o.clip.y;
            #endif
            o.origin = float4(center,z,halfLength);
            o.axes = float4(dir,hash(roll+93),curve);
            o.section = section;
            o.brush = float4(random,hash(cell+35),hash(cell+69),hash(cell+29));
            o.start = .135 + .80*strokeOrder(float2(uv.x,1-uv.y));
            return o;
        }

        float4 Hatch(Fan i) : SV_Target
        {
            float2 p = i.uv*_Paper.xy;
            float2 delta = p-i.origin.xy;
            float2 axis = float2(-i.axes.y,i.axes.x);
            float x = dot(delta,i.axes.xy);
            float y = dot(delta,axis);
            float dz = relief(i.uv, i.origin.z);
            float u = x/i.origin.w;
            float3 color = sqrt(tex2D(_World,i.uv).rgb);
            float value = dot(color,float3(.28,.57,.15));
            float shade = 1-smoothstep(.065,.45,value);
            float coverage = (1-smoothstep(16,52,abs(dz)/(1+.6*i.axes.w))) * (1-smoothstep(19,26,abs(y)));
            float arc = dot(i.section,float3(delta,dz));
            float bow = (i.brush.x-.5)*(13-8*i.axes.w);
            float sway = noise(p*.076)-.5;
            float grain = noise(p*.52)-.5;
            float trail = arc + bow*u*u + sway*.88 + grain*.32;
            float2 loading = 0;
            // A solitary flick, a pair or a longer run. Neighbouring strokes
            // have different starts, pressure, curvature and points of lift.
            float count = 1+floor(4.98*i.axes.z*i.axes.z + i.axes.w*.85);
            float offset = -1.93*(count-1);
            [unroll] for (int k=0;k<6;k++)
            {
                float a = hash(i.brush.xy*127+k), b = hash(i.brush.zw*101+k);
                float v = (u+(a-.5)*.50)*lerp(1.30,2.52,b*b);
                float taper = saturate(1-v*v) * step(k+.5,count);
                // Unequal spacing across the stroke, independent of its length.
                // Let close pairs diverge and leave occasional broad strips of paper.
                float gap = hash(i.brush.zx*395 + float2(k,2*k));
                float lean = hash(i.brush.yw*223 - k)-.5;
                offset += 1.48 + 7.65*gap*gap;
                float path = offset-3.9 + lean*(2.4+u*5.6) + (b-.5)*u*u*7;
                path += (noise(float2(u*2.8,75*a))-.5)*1.16;
                float nib = (.28+.55*a)*taper;
                float weight = (1-smoothstep(.0,nib+.39,abs(trail-path)))*taper*(.29+.46*b+.20*grain);
                // Stagger neighbouring strokes and run the pen from tip to tip.
                // Weight the timing by pressure so overlapping strokes blend.
                float arrival = i.start + min(1,(1-i.start)/.24)*(.026*k + .055*(1+v));
                loading += weight*float2(1,arrival);
            }
            float crowded = smoothstep(.24,.58,tex2Dlod(_Density,float4(i.uv,0,3.68)).a);
            float2 ink = loading*shade*coverage*(.32+.80*i.brush.w)*(.68+.40*i.axes.w)*(1-.84*crowded);
            return float4(ink,0,0);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Study
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Develop
            ENDCG
        }
        Pass
        {
            Blend One One
            ColorMask RG
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex Place
            #pragma fragment Hatch
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Detail
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FullScreen
            #pragma fragment Lift
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FullScreen
            #pragma fragment Present
            ENDCG
        }
        Pass
        {
            Name "TitlePage"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FullScreen
            #pragma fragment TitlePage
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FullScreen
            #pragma fragment LiveDeck
            ENDCG
        }
    }
}
