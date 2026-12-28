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
        float4 _Timing; // elapsed, drawing, drying and desaturation times in seconds
        float2 _PaperFade; // start and end times in seconds from opening
        sampler2D _BlitTexture, _Page;
        float4 _Lift; // page scale, return progress and current width in paper units
        sampler2D _Letters;
        float4 _InkRect[6], _InkSample[6];
        float4 _Quill; // atlas texel size, pen start and absorption time
        float4 _Hover, _LeafCenters;
        float _HeaderY, _BackHover, _Turn, _ListProgress, _Panel;
        sampler2D _Keys;
        float4 _Sheet; // texel size, rows per column, total entries
        float4 _KeyColumns; // left and right column origins, shared extent
        float4 _KeySample[80]; // left edge, baseline, ink width, scale

        // Inverse depth varies linearly on a plane. Its second differences
        // pick out the direction of maximum bend on a curved surface.
        sampler2D _Depth, _World;
        float4 _Paper, _Lens;
        float _Variation;
        float4 _Drops[3];
        sampler2D _Density;
        float4 _Pivot[4], _Bore[4];

        float eyeDepth(float2 uv)
        {
            float raw = tex2Dlod(_Depth, float4(uv,0,0)).r;
            #if defined(UNITY_REVERSED_Z)
                raw = 1 - raw;
            #endif
            return (_Lens.x*_Lens.y) / lerp(_Lens.y,_Lens.x,raw);
        }

        float relief(float2 uv, float z)
        {
            return _Paper.z*(1-z/eyeDepth(uv));
        }

        // Accentuate the nearer side of a silhouette, even for a pale sail
        // against a pale sky. Keep the sea's distant ripples in lighter ink.
        float silhouette(float2 uv, float2 d)
        {
            float z = eyeDepth(uv);
            float2 dx = float2(d.x,0), dy = float2(0,d.y);
            float4 farSide = float4(eyeDepth(uv-dx),eyeDepth(uv+dx),eyeDepth(uv-dy),eyeDepth(uv+dy));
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

        float3 tone(float2 uv)
        {
            // Work in perceptual space to keep detail in the dark timbers and iron.
            return sqrt(tex2D(_MainTex, uv).rgb);
        }

        // The depression on the dark side of an edge gives one nib mark, even on a rope.
        float contour(float2 uv, float2 d, float3 center, out float contrast)
        {
            float3 l = tone(uv - float2(d.x,0)), r = tone(uv + float2(d.x,0));
            float3 b = tone(uv - float2(0,d.y)), t = tone(uv + float2(0,d.y));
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
            float3 c = tone(i.uv);
            float contrast;
            contour(i.uv,1/_Paper.xy,c,contrast);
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
            float3 sampleColor = tone(nib);
            float value = dot(sampleColor, float3(.28,.57,.15));
            float2 fine = max(.85*unit, .88/size);
            float closeContrast, farContrast, ignored;
            float narrow = contour(nib, fine, sampleColor, closeContrast);
            float broad = contour(nib, 2.0*unit, sampleColor, farContrast);
            // Require a visible edge too, so depth alone cannot draw through water.
            outer *= smoothstep(.043,.155,max(closeContrast,farContrast));
            float pressure = .76 + .31*fleck + .21*tooth + .52*drift.y + .22*cloud;
            float ink = (smoothstep(.006,.141,narrow)*.69 + smoothstep(.013,.175,broad)*.25)*pressure;

            // A light searching stroke occasionally runs alongside the finished one.
            float2 ghost = nib + unit*(7.1*drift.yx + 1.2*shake);
            ink += .25*(1-outer)*smoothstep(.009,.113,contour(ghost, fine, tone(ghost), ignored)) *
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
            float2 spread = (.40 + dry*1.06)/_Paper.xy;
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
            // Retrace the actual stroke order back to the upper left. The
            // paper channel is untouched, including all its stains and fibres.
            float undo = smoothstep(0,.68,_Turn);
            float stop = lerp(1.09,-.09,undo);
            float outline = smoothstep(-.08,.08,stop-marks.a);
            float hatchLeft = smoothstep(-.055,.055,stop-hatch.g/max(hatch.r,.0001));
            float ink = (marks.r*pressure + bleed*.42)*outline +
                        saturate(shade*outline+hatch.r*pen*hatchLeft);
            wash = max(wash,smoothstep(0,.35,_Turn));
            ink *= smoothstep(0,.22,_Timing.x);
            // Lay the ink over the grayscale exposure at full strength. Only
            // the surface beneath the marks fades from the scene to the paper.
            float3 paper = parchment(marks.b);
            if (_Panel > .5) return float4(GammaToLinearSpace(paper),1);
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
            return float4(GammaToLinearSpace(lerp(paper,float3(.123,.087,.069),saturate(ink))),1);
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
        float3 keyDeposit(float2 at, float2 dx, float2 dy, float start)
        {
            float2 mark = tex2Dgrad(_Keys,at,dx,dy).rg;
            float touch = start + .12 * mark.g / max(mark.r,.0001);
            float age = _ListProgress - touch;
            // The fine core lands first. Outer fibres keep drinking until
            // the whole page settles, and give up their ink first on Back.
            float edge = saturate((age-.09)/(1-touch-.09));
            return mark.r * float3(smoothstep(0,.083,age),smoothstep(.018,.31,age),edge*edge);
        }

        float3 keyList(float3 paper, float2 p, float2 stepX, float2 stepY)
        {
            float extent = _KeyColumns.z;
            int column = p.x >= _Lift.w*.5 ? 1 : 0;
            float x = p.x - (column == 0 ? _KeyColumns.x : _KeyColumns.y);
            float pitch = 731/_Sheet.z;
            int row = int(floor((p.y-127)/pitch));
            if (row < 0 || row >= _Sheet.z || row + column*_Sheet.z >= _Sheet.w) return paper;
            int side = x >= extent*.55 ? 1 : 0;
            float4 sampleBox = _KeySample[row*4+column*2+side];
            // PauseKeys fits 28 units above the baseline and 13 below,
            // with a unit of clearance on each side. Fit the whole line
            // when extra bindings shorten the rows.
            float rowScale = min(1,pitch/43);
            float sy = sampleBox.w * rowScale;
            float sx = min(sy,(extent*(side == 0 ? .55 : .45)-10)/sampleBox.z);
            float span = sampleBox.z * sx;
            float left = side == 0 ? 0 : extent-span;
            float2 local = float2(x-left,p.y-(127+row*pitch+29*rowScale));
            if (local.x < -3 || local.x > span+3) return paper;

            // One front crosses the whole writing area, including the gutter.
            // Blend the diagonal with the scene's irregular pen order.
            float2 page = saturate(float2((p.x-_KeyColumns.x)/(_Lift.w-2*_KeyColumns.x),
                                          (p.y-127)/731));
            float order = lerp(dot(page,float2(.49,.51)),strokeOrder(page),.42);
            float start = .038 + .45*order;
            if (_ListProgress <= start) return paper;

            float2 scale = _Sheet.xy/float2(sx,-sy);
            float2 uv = _Sheet.xy * sampleBox.xy + local*scale;
            float2 dx = stepX*scale, dy = stepY*scale;
            float3 core = keyDeposit(uv,dx,dy,start);
            float fibre = noise(p*float2(.8,2.4));
            float pulp = noise(p*.52+13);
            // Draw from two distances along the paper grain. Sampling the
            // same stroke at both radii keeps counters open as the ink grows.
            float2 wick = scale * float2(.50+.36*pulp,.40+.32*fibre);
            float2 across = float2(wick.x,-wick.y);
            float nearInk = .25*(keyDeposit(uv+wick,dx,dy,start).y + keyDeposit(uv-wick,dx,dy,start).y
                               + keyDeposit(uv+across,dx,dy,start).y + keyDeposit(uv-across,dx,dy,start).y);
            float2 edge = scale * float2(1.15+.67*pulp,.96+.54*fibre);
            float farInk = .25*(keyDeposit(uv+float2(edge.x,0),dx,dy,start).z + keyDeposit(uv-float2(edge.x,0),dx,dy,start).z
                              + keyDeposit(uv+float2(0,edge.y),dx,dy,start).z + keyDeposit(uv-float2(0,edge.y),dx,dy,start).z);
            float load = core.x*(.77+.16*fibre) + .17*core.y + 1.03*nearInk + (.55+.48*pulp)*farInk;
            if (load < .001) return paper;
            float3 ink = side == 0 ? float3(.235,.15,.09) : float3(.15,.09,.048);
            ink *= .78 + .25*pulp + .19*fibre;
            return paper * GammaToLinearSpace(lerp(float3(1,1,1),ink,saturate(load)));
        }

        float3 writeLabel(float3 background, float2 p, float2 stepX, float2 stepY, int row, int mark,
                          bool header, float clock, float wet, float opacity)
        {
            [branch] if (clock <= 0 || opacity <= 0) return background;
            float4 rect = _InkRect[mark];
            if (mark == 4) rect.y = _InkRect[row].y + _LeafCenters[row] - .5*rect.w;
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
            float3 transmission = lerp(float3(1,1,1),ink,strength*opacity);
            return background * GammaToLinearSpace(transmission);
        }

        float3 lettering(float3 background, float2 uv)
        {
            if (_Panel > .5) return background;
            float clock = _Timing.x - _Quill.z;
            float2 p = float2(uv.x*_Lift.w, (1-uv.y)*_Paper.y);
            float2 stepX = ddx(p), stepY = ddy(p);
            [branch] if (_ListProgress > .038 && p.y >= 127)
                background = keyList(background,p,stepX,stepY);
            // Work in the original label coordinates for both the arrow
            // and the heading, including the early bounds check on wide screens.
            bool header = p.y < _HeaderY + 76;
            if (header) p.x -= _KeyColumns.x - _InkRect[2].x;
            [branch] if (clock <= 0 || p.x > _InkRect[0].x + _InkRect[0].z + 8) return background;
            // The original line stays on its baseline until it disappears.
            // Restart the quill from the first stroke at the top of the sheet.
            float menu = 1-smoothstep(.12,.48,_Turn);
            clock = min(clock,gestureClock(saturate(1-_Turn/.48)));
            int row = p.y < _InkRect[1].y-8 ? 0 : p.y < _InkRect[2].y-6 ? 1 : p.y < _InkRect[3].y-6 ? 2 : 3;
            if (header)
            {
                row = 2;
                clock = gestureClock(smoothstep(.25,1,_Turn));
            }
            float wet = header ? _BackHover : _Hover[row];
            float opacity = header ? 1 : menu;
            int mark = row;
            if (p.x < _InkRect[row].x - 5)
            {
                if (header)
                {
                    mark = 5;
                    clock = gestureClock(smoothstep(.22,.85,_Turn));
                }
                else
                {
                    mark = 4;
                    clock = min(clock,gestureClock(smoothstep(0,1,wet)));
                }
            }
            return writeLabel(background,p,stepX,stepY,row,mark,header,clock,wet,opacity);
        }

        // Render the drifting Windward view directly. Paper grain stays in
        // screen space while the pen tracks the live water and ridgelines.
        float3 shoreTone(float2 uv)
        {
            return sqrt(max(0,tex2D(_BlitTexture,uv).rgb));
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
            float2 unit = 1/_Paper.xy;
            float2 nib = i.uv + unit*(drift*1.5 + .4*fleck + .2*tooth);
            float3 c = shoreTone(nib);
            float2 dx = float2(unit.x,0), dy = float2(0,unit.y);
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
            float hatchInk = 1-smoothstep(.06,.24,abs(frac(hatch*.19)-.5));
            landInk += dark*(.08+.16*accent+.42*accent*hatchInk);
            float cloudEdge = 1-smoothstep(.002,.017,abs(c.r-.745));
            landInk += cloudEdge*(.2+accent*.48)*smoothstep(.72,.83,c.b)*smoothstep(.001,.008,contrast);
            // Lift the broad wash, retaining dark tips where the crests turn.
            float pigment = 1-c.g*c.g;
            float seaInk = .08*pigment + smoothstep(.34,.96,pigment)*(.84+.37*accent);
            float beach = saturate((max(l.r,r.r)+max(t.r,b.r)-.16)*1.3);
            float ink = lerp(max(.92*shore,landInk),max(seaInk,.82*beach),water)*toothMark;
            // Let the drawing run out before the text without boxing the margin.
            float margin = smoothstep(224,600,p.x + 95*cloud + 42*drift.x);
            ink *= lerp(.055,1,margin);
            ink *= _Panel > .5 ? .08 : 1;
            float3 background = GammaToLinearSpace(lerp(paper,float3(.123,.087,.069),saturate(ink)));
            if (_Panel > .5 || p.x > 560) return float4(background,1);

            int row = p.y < _InkRect[1].y-3 ? 0 : p.y < _InkRect[2].y-6 ? 1 : p.y < _InkRect[3].y-3 ? 2 : 3;
            bool heading = p.y < 220;
            float wet = heading ? 0 : _Hover[row];
            int mark = heading ? 5 : p.x < _InkRect[row].x-5 ? 4 : row;
            float clock = _Timing.x;
            if (mark == 4) clock = min(clock,gestureClock(smoothstep(0,1,wet)));
            return float4(writeLabel(background,p,stepX,stepY,row,mark,false,clock,wet,1),1);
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
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex FullScreen
            #pragma fragment TitlePage
            ENDCG
        }
    }
}
