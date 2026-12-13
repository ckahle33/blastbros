using System;
using static System.MathF;

namespace BlastBros
{
    internal enum Cue
    {
        Launch, Spring, Confetti, Seek, Bubble, Lift, Jumbo,
        Boom, Pop, Mega, Party, Splatter, Boing, Stick, Moon, Whistle, Bonk,
        Jump, Land, Pad, Ball, Tumble, Return,
        Click, Ding, Tick, Victory, Defeat, Start, Swap,
        SpringBlast, SeekBlast, LunarBlast, Count
    }

    // Render once at startup. All layer offsets and envelope times are in seconds.
    internal static class SoundBank
    {
        public const int Rate = 44100;
        const float Tau = 2f * PI;

        sealed class Mix
        {
            readonly float[] data;
            readonly Random noise;
            public Mix(float seconds, Cue cue)
            {
                data = new float[(int)(seconds * Rate)];
                noise = new Random(71 + (int)cue);
            }

            // A fast pitch bend, followed by a sustained note. Integrating frequency
            // lets a spring wobble without phase jumps as it settles.
            public void Tone(float at, float from, float to, float bend, float decay, float level,
                float wobble = 0, float speed = 9, float attack = .002f)
            {
                float phase = 0, shape = 1, amp = level;
                float glide = Exp(-1f / (Rate * bend)), fade = Exp(-1f / (Rate * decay));
                for (int i = (int)(at * Rate), j = 0; i < data.Length && amp > .0002f; i++, j++)
                {
                    float t = j / (float)Rate;
                    float hz = to + (from - to) * shape;
                    if (wobble != 0) hz *= 1 + wobble * Sin(Tau * speed * t);
                    phase += Tau / Rate * hz;
                    if (phase >= Tau) phase -= Tau;
                    data[i] += amp * Min(1, t / attack) * Sin(phase);
                    shape *= glide;
                    amp *= fade;
                }
            }

            // Sweep two low-pass filters together and subtract them for band-limited air.
            public void Air(float at, float from, float to, float decay, float level, float attack = .002f)
            {
                float a = 0, b = 0, amp = level;
                float cutoff = 1 - Exp(-Tau * from / Rate), end = 1 - Exp(-Tau * to / Rate);
                float fade = Exp(-1f / (Rate * decay));
                for (int i = (int)(at * Rate), j = 0; i < data.Length && amp > .0002f; i++, j++)
                {
                    float white = 2 * (float)noise.NextDouble() - 1;
                    a += cutoff * (white - a);
                    b += cutoff * .16f * (white - b);
                    data[i] += amp * Min(1, j / (Rate * attack)) * (a - b);
                    cutoff = end + (cutoff - end) * fade;
                    amp *= fade;
                }
            }

            public void Bell(float at, float hz, float level, float decay = .14f)
            {
                Tone(at, hz, hz, .01f, decay, level, attack: .005f);
                Tone(at, hz * 2.01f, hz * 2, .07f, decay * .55f, level * .29f);
                Tone(at, hz * 3.98f, hz * 3.98f, .01f, decay * .22f, level * .11f);
            }

            public void Thump(float at, float hz, float tail, float level)
            {
                Tone(at, hz * 3.8f, hz, tail * .18f, tail, level);
                Tone(at, hz * 5, hz * 2.01f, tail * .16f, tail * .72f, level * .45f);
                Air(at, 6800, 1100, .018f, level * 1.4f);
            }

            public float[] Finish(float peak, float echo)
            {
                float dc = 0, hottest = .001f;
                int delay = (int)(Rate * .091f);
                for (int i = 0; i < data.Length; i++)
                {
                    if (i >= delay) data[i] += echo * data[i - delay];
                    dc += .002f * (data[i] - dc);
                    float edge = Min(1, Min(i / 48f, (data.Length - 1 - i) / 840f));
                    float x = data[i] - dc;
                    data[i] = edge * x / Sqrt(1 + x * x);
                    hottest = Max(hottest, Abs(data[i]));
                }
                for (int i = 0; i < data.Length; i++) data[i] *= peak / hottest;
                return data;
            }
        }

        public static void Build(Action<Cue, float[]> emit, Func<Cue, bool> alreadyLoaded = null)
        {
            void Render(Cue cue, float seconds, float peak, Action<Mix> layers, float echo = 0)
            {
                if (alreadyLoaded != null && alreadyLoaded(cue)) return;
                var m = new Mix(seconds, cue);
                layers(m);
                emit(cue, m.Finish(peak, echo));
            }

            // Fallbacks if a project is missing the rendered audio files.
            void Takeoff(Cue cue, float body, Action<Mix> accent)
            {
                Render(cue, .55f, .71f, m => {
                    m.Thump(0, body, .057f, .7f);
                    m.Air(.012f, 900, 5900, .082f, 1.24f, .026f);
                    accent(m);
                });
            }
            Takeoff(Cue.Launch, 95, m => m.Tone(.017f, 660, 132, .05f, .062f, .36f));
            Takeoff(Cue.Spring, 118, m => m.Tone(.009f, 180, 555, .064f, .084f, .54f, .18f, 13));
            Takeoff(Cue.Confetti, 140, m => {
                m.Tone(.018f, 490, 782, .035f, .069f, .44f, .027f);
                m.Tone(.025f, 615, 982, .035f, .065f, .28f);
                m.Air(.105f, 8100, 3000, .035f, .7f);
            });
            Takeoff(Cue.Seek, 85, m => {
                m.Tone(0, 1220, 390, .024f, .06f, .35f);
                m.Tone(.078f, 590, 1180, .042f, .072f, .29f, .036f, 17);
            });
            Takeoff(Cue.Bubble, 130, m => {
                m.Tone(0, 160, 660, .052f, .053f, .62f);
                m.Tone(.079f, 245, 1030, .035f, .044f, .39f);
            });
            Takeoff(Cue.Lift, 84, m => {
                m.Tone(0, 205, 780, .16f, .12f, .41f, .015f);
                m.Bell(.08f, 988, .24f);
            });
            Takeoff(Cue.Jumbo, 52, m => {
                m.Tone(.016f, 260, 65, .105f, .15f, .62f, .09f, 11);
                m.Air(.03f, 1950, 270, .125f, 1.9f);
                m.Thump(.113f, 64, .09f, .48f);
            });

            void Blast(Cue cue, float hz, float tail, Action<Mix> accent = null)
            {
                Render(cue, tail * 6, .83f, m => {
                    m.Thump(0, hz, tail * .8f, .93f);
                    m.Air(.004f, 3600, 140, tail * .67f, 2.35f);
                    m.Air(.024f, 670, 78, tail, 3.5f, .04f);
                    m.Thump(.069f, hz * .86f, tail * .62f, .32f);
                    accent?.Invoke(m);
                }, .13f);
            }
            Blast(Cue.Boom, 65, .154f);
            Blast(Cue.SpringBlast, 94, .12f);
            Blast(Cue.SeekBlast, 72, .14f);
            Blast(Cue.LunarBlast, 54, .21f);
            Blast(Cue.Mega, 47, .26f, m => {
                m.Thump(.155f, 49, .23f, .79f);
                m.Air(.165f, 1600, 125, .225f, 2.4f);
                m.Tone(.15f, 205, 75, .15f, .21f, .34f, .11f, 7);
            });
            Blast(Cue.Party, 105, .135f, m => {
                for (int i = 0; i < 6; i++)
                {
                    float at = .049f + i * .037f;
                    m.Air(at, 9200, 2100, .015f, .81f);
                    m.Tone(at, 290 + i * 64, 850 + i * 117, .02f, .024f, .4f);
                }
            });
            Blast(Cue.Splatter, 86, .125f, m => {
                for (int i = 0; i < 5; i++)
                    m.Tone(.035f + i * .043f, 150 + i * 47, 500 - i * 51, .018f, .042f, .46f, .13f, 14);
            });
            Render(Cue.Pop, .25f, .67f, m => {
                m.Thump(0, 145, .042f, .83f);
                m.Tone(0, 235, 775, .038f, .03f, .46f);
            });
            Render(Cue.Boing, .47f, .57f, m => {
                m.Thump(0, 137, .048f, .4f);
                m.Tone(0, 156, 459, .065f, .11f, .49f, .21f, 12);
                m.Tone(.058f, 785, 318, .087f, .08f, .23f, .19f, 12);
            });
            Render(Cue.Stick, .31f, .61f, m => {
                m.Air(0, 4500, 650, .044f, 1);
                m.Tone(0, 760, 117, .023f, .063f, .7f);
                m.Tone(.062f, 310, 610, .032f, .038f, .45f);
            });
            Render(Cue.Moon, 1.52f, .47f, m => {
                m.Air(0, 630, 4200, .32f, .32f, .17f);
                m.Tone(0, 130, 392, .23f, .43f, .31f, .008f, 5, .068f);
                m.Bell(.035f, 587, .43f, .28f);
                m.Bell(.148f, 880, .35f, .27f);
                m.Bell(.251f, 1175, .31f, .24f);
            }, .28f);

            Render(Cue.Whistle, 1.09f, .43f, m => {
                m.Tone(0, 670, 1350, .052f, .105f, .49f, .012f, 7, .02f);
                m.Tone(.127f, 1300, 115, .35f, .55f, .5f, .029f, 8, .036f);
                m.Air(.13f, 2600, 340, .3f, .36f, .08f);
                m.Thump(.89f, 117, .039f, .34f);
            }, .1f);
            Render(Cue.Bonk, .31f, .64f, m => {
                m.Thump(0, 149, .043f, .6f);
                m.Tone(.001f, 635, 409, .027f, .065f, .52f);
                m.Bell(.007f, 1046, .26f, .058f);
            });
            Render(Cue.Jump, .235f, .5f, m => {
                m.Air(0, 1800, 5400, .045f, .7f);
                m.Tone(.01f, 194, 510, .068f, .055f, .47f, .024f);
            });
            Render(Cue.Land, .26f, .74f, m => {
                m.Thump(0, 92, .049f, .79f);
                m.Thump(.031f, 116, .035f, .37f);
                m.Air(.021f, 2300, 530, .052f, .68f);
            });
            Render(Cue.Pad, .61f, .62f, m => {
                m.Thump(0, 96, .085f, .61f);
                m.Tone(0, 114, 885, .204f, .163f, .5f, .063f, 12);
                m.Tone(.043f, 225, 1320, .24f, .135f, .25f);
                m.Air(.021f, 900, 7200, .11f, .83f, .044f);
            }, .12f);
            Render(Cue.Ball, .235f, .61f, m => {
                m.Thump(0, 173, .041f, .65f);
                m.Tone(.002f, 380, 237, .02f, .041f, .45f, .042f, 19);
            });
            Render(Cue.Tumble, .57f, .52f, m => {
                m.Tone(0, 228, 595, .11f, .13f, .42f, .19f, 12, .025f);
                m.Air(0, 2400, 470, .14f, 1.25f, .037f);
            });
            Render(Cue.Return, .49f, .5f, m => {
                m.Tone(0, 127, 520, .1f, .091f, .36f);
                m.Bell(.1f, 784, .41f, .087f);
            });

            Render(Cue.Click, .105f, .5f, m => {
                m.Tone(0, 803, 482, .009f, .015f, .54f);
                m.Air(0, 6810, 1400, .008f, .52f);
                m.Tone(.018f, 1050, 745, .011f, .013f, .21f);
            });
            Render(Cue.Swap, .17f, .53f, m => {
                m.Air(0, 580, 4900, .044f, 1.15f);
                m.Thump(.044f, 164, .023f, .46f);
                m.Bell(.047f, 650, .24f, .027f);
            });
            Render(Cue.Tick, .105f, .5f, m => m.Bell(0, 986, .5f, .021f));
            Render(Cue.Ding, .61f, .59f, m => {
                m.Bell(0, 784, .56f);
                m.Bell(.085f, 1175, .54f);
                m.Bell(.089f, 587, .28f);
            }, .12f);
            Render(Cue.Start, .92f, .61f, m => {
                m.Bell(0, 392, .48f);
                m.Bell(.073f, 523, .53f);
                m.Bell(.15f, 784, .54f);
                m.Thump(.15f, 98, .1f, .37f);
            }, .15f);
            Render(Cue.Victory, 1.94f, .68f, m => {
                float[] notes = { 523, 659, 784, 1047, 988, 1175, 1319 };
                for (int i = 0; i < notes.Length; i++)
                {
                    float at = i * .121f + (i >= 4 ? .121f : 0);
                    m.Bell(at, notes[i], .52f, i == 6 ? .29f : .117f);
                    m.Bell(at, notes[i] * .5f, .32f);
                }
                m.Thump(0, 65, .12f, .46f);
                m.Thump(.363f, 98, .125f, .52f);
                m.Thump(.847f, 65, .17f, .61f);
                m.Air(.847f, 9000, 4200, .21f, .38f);
                m.Bell(.847f, 784, .36f, .28f);
                m.Bell(.847f, 523, .39f, .33f);
            }, .16f);
            Render(Cue.Defeat, 1.54f, .58f, m => {
                m.Bell(0, 523, .49f);
                m.Bell(.196f, 440, .5f);
                m.Bell(.393f, 349, .47f);
                m.Tone(.606f, 329, 177, .21f, .35f, .46f, .041f, 5, .021f);
                m.Tone(.606f, 493, 265, .21f, .29f, .24f, .041f, 5, .021f);
            }, .11f);
        }
    }
}
