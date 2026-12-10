// Shared body of TouchGrass/Grass: the SM4.5 subshader (indirect, procedural) and the WebGL2 subshader include it.
            fixed4 _Base, _Tip, _Dry;
            float _Wind, _WidthMul, _Stub;
            sampler2D _TGLight;
            float4 _TGLightRect;
            float _TGShadeAmt;    // 0 = off

            // GrassField keeps every blade's matrix resident on the GPU and draws each cell indirectly:
            // _MatBase is where the cell's blades start in _Mats
            #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
            StructuredBuffer<float4x4> _Mats;
            float _MatBase;
            #endif

            void setup()
            {
                #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
                unity_ObjectToWorld = _Mats[(uint)_MatBase + unity_InstanceID];
                #endif
            }

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 rnd : TEXCOORD1;   // x per-blade, y lush patch, z dry patch, w straw pick
                float3 wpos : TEXCOORD2;
                float3 nrm : TEXCOORD3;
                float3 env : TEXCOORD4;   // x hill sun facing, y cloud shadow, z gust
                float3 side : TEXCOORD5;  // across-the-blade direction, for the folded midrib
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float len = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                v.vertex.x *= _WidthMul;
                // stubble keeps only the lower segment: the upper rows fold flat onto it, so a cut
                // stalk ends blunt instead of in a little pointed tooth
                if (_Stub > 0.5) { v.vertex.y = min(v.vertex.y, 0.38); v.vertex.z = min(v.vertex.z, 0.0405); }
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                float h = v.uv.y * v.uv.y;

                // wind: a steady lean, gust fronts rolling across the hill, and a per-blade flutter
                float2 wd = _TGWind.xy;
                float g = tgFbm(origin.xz * 0.05 - wd * _Time.y * _TGWind.w);
                float gust = smoothstep(0.4, 0.8, g);
                float ph = dot(origin.xz, float2(0.35, 0.27));
                float flutter = sin(_Time.y * 2.3 + ph) * 0.6 + sin(_Time.y * 4.3 + ph * 1.7) * 0.25;
                float bend = (_TGWind.z * (0.25 + gust * 1.1) + flutter * _Wind * (0.5 + gust)) * h * len;
                wp.xz += wd * bend;
                wp.y -= abs(bend) * 0.45 * h;

                // blades part around the player's feet
                float2 dp = origin.xz - _TGPlayer.xz;
                float dl = length(dp);
                float push = saturate(1.0 - dl / _TGPlayer.w);
                push = push * push * h * len;
                wp.xz += dp / max(dl, 1e-3) * push * 1.1;
                wp.y -= push * 0.55;

                o.pos = mul(UNITY_MATRIX_VP, wp);
                o.uv = v.uv;
                o.wpos = wp.xyz;
                float3 face = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
                o.nrm = normalize(lerp(face, float3(0, 1, 0), 0.4));
                o.side = normalize(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));

                o.rnd.x = tgHash(origin.xz * 1.37);
                o.rnd.y = tgFbm(origin.xz * 0.045 + 11.0);
                o.rnd.z = smoothstep(0.55, 0.85, tgFbm(origin.xz * 0.03 + 3.0));
                o.rnd.w = tgHash(origin.xz * 2.91 + 5.0);

                float2 luv = (origin.xz - _TGLightRect.xy) * _TGLightRect.z;
                o.env.x = tex2Dlod(_TGLight, float4(luv, 0, 0)).r;
                o.env.y = tgCloudShadow(origin.xz);
                o.env.z = gust;
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.wpos);
                float3 N = normalize(i.nrm);
                if (dot(N, V) < 0) N = -N;
                // blades are folded along the midrib: each half faces the light a little differently
                float across = i.uv.x - 0.5;
                N = normalize(N + i.side * across * 1.4 * (1.0 - i.uv.y * 0.6));
                float3 L = _TGSunDir;
                bool stub = _Stub > 0.5;
                float y = stub ? saturate(i.uv.y / 0.38) : i.uv.y;

                // colour: deep roots, bright tips, lush and sun-dried patches, the odd straw blade
                float3 alb = lerp(_Base.rgb, _Tip.rgb, smoothstep(0.0, 1.0, y));
                alb *= lerp(0.80, 1.16, i.rnd.x);
                alb *= lerp(0.86, 1.10, i.rnd.y);
                alb = lerp(alb, _Dry.rgb * lerp(0.55, 1.0, y), i.rnd.z * 0.32 * y);
                float straw = step(0.975, i.rnd.w);
                alb = lerp(alb, _Dry.rgb * lerp(0.5, 0.95, y), straw * 0.75);
                alb *= 1.0 - 0.10 * (1.0 - smoothstep(0.0, 0.12, abs(across)));   // darker vein
                if (stub)
                {
                    // fresh-cut lawn: lush mid-green stalks with a pale, juicy cut end
                    alb = lerp(_Base.rgb, _Tip.rgb, 0.45 + 0.35 * y) * lerp(0.86, 1.10, i.rnd.x) * lerp(0.92, 1.06, i.rnd.y);
                    alb = lerp(alb, float3(0.42, 0.66, 0.18), smoothstep(0.85, 1.0, y) * 0.2);
                }

                // light
                float ao = stub ? lerp(0.48, 1.0, y) : lerp(0.16, 1.0, smoothstep(0.0, 0.9, y));
                float sunVis = saturate(i.env.x * 1.1) * i.env.y;
                if (_TGShadeAmt > 0.0)
                {
                    // ragged edge, like the shadow of a real cloud drifting over the foreground
                    float sd = distance(i.wpos.xz, _TGShade.xy) + (tgFbm(i.wpos.xz * 0.04) - 0.5) * 14.0;
                    sunVis *= 1.0 - _TGShadeAmt * (1.0 - smoothstep(_TGShade.z, _TGShade.w, sd));
                }
                float wrap = saturate((dot(N, L) + 0.55) / 1.55);
                if (stub) wrap = lerp(wrap, 0.85, 0.5);   // short stalks catch light from every side
                float3 sun = _TGSunCol * wrap * sunVis;
                float back = pow(saturate(dot(-V, L)), 3.0);
                float3 trans = _TGSunCol * float3(0.62, 0.80, 0.16) * back * y * y * sunVis * 1.3;
                float3 Hh = normalize(L + V);
                float spec = pow(saturate(dot(N, Hh)), 40.0) * 0.22 * y * sunVis;
                float sheen = i.env.z * y * y * 0.10 * sunVis;
                float3 amb = lerp(_TGGroundAmb, _TGSkyTop, 0.35 + 0.65 * y) * 0.62;

                float3 c = alb * (sun + amb) * ao + trans * ao + (spec + sheen) * _TGSunCol * float3(0.9, 1.0, 0.75);
                c = tgFog(tgMeadow(c, i.wpos.xz), i.wpos);
                return fixed4(c, 1);
            }
