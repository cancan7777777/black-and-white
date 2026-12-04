using System;

namespace Othello.Basic {
    // Original eight-bar miniatures. Melody rows use MIDI pitches, 0 for rest
    // and -1 to tie the previous note for one more subdivision.
    internal static class MusicScore {
        internal const int SampleRate = 22050;
        internal static readonly string[] Names = { "落子听雨", "木纹慢拍", "夜航星盘" };
        private static readonly Lazy<short[]>[] recordings = {
            new Lazy<short[]>(delegate { return Compose(0); }),
            new Lazy<short[]>(delegate { return Compose(1); }),
            new Lazy<short[]>(delegate { return Compose(2); })
        };
        private static readonly int[][][] chords = {
            new int[][] {
                new[] {50,57,61,66}, new[] {47,54,57,62}, new[] {43,50,54,59}, new[] {45,52,59,61},
                new[] {50,57,61,66}, new[] {42,49,54,57}, new[] {43,50,54,59}, new[] {45,52,57,61}
            },
            new int[][] {
                new[] {48,55,59,64}, new[] {45,52,55,60}, new[] {41,48,52,57}, new[] {43,50,53,59},
                new[] {40,47,50,55}, new[] {45,52,55,60}, new[] {41,48,52,57}, new[] {43,50,55,59}
            },
            new int[][] {
                new[] {45,52,55,60}, new[] {41,48,52,57}, new[] {48,55,59,64}, new[] {43,50,55,59},
                new[] {45,52,55,60}, new[] {50,57,60,65}, new[] {41,48,52,57}, new[] {40,47,52,59}
            }
        };
        private static readonly int[][][] melodies = {
            new int[][] {
                new[] {0,69,73,-1,71,69,66,-1}, new[] {62,-1,66,69,-1,-1,0,66},
                new[] {67,-1,71,74,-1,71,69,-1}, new[] {64,66,69,-1,-1,-1,0,0},
                new[] {0,69,73,76,-1,74,71,-1}, new[] {69,-1,66,-1,61,64,66,-1},
                new[] {67,-1,71,69,67,66,64,-1}, new[] {64,-1,61,-1,62,-1,-1,0}
            },
            new int[][] {
                new[] {67,-1,0,64,67,71}, new[] {72,-1,69,-1,67,64},
                new[] {65,-1,0,69,72,76}, new[] {74,-1,71,67,-1,0},
                new[] {67,71,74,-1,71,67}, new[] {69,-1,72,76,-1,72},
                new[] {69,-1,65,64,-1,62}, new[] {62,-1,59,62,-1,0}
            },
            new int[][] {
                new[] {0,0,76,-1,72,-1,-1,0}, new[] {69,-1,-1,0,72,76,-1,0},
                new[] {79,-1,76,-1,-1,0,74,-1}, new[] {71,-1,-1,-1,67,-1,0,0},
                new[] {0,72,76,-1,79,-1,81,-1}, new[] {77,-1,-1,74,72,-1,0,69},
                new[] {72,-1,69,-1,-1,-1,67,65}, new[] {64,-1,-1,0,71,-1,-1,0}
            }
        };
        private static readonly double[][] waves = MakeWavetables();

        internal static short[] Render(int track) { return recordings[track].Value; }

        private static double[][] MakeWavetables() {
            double[][] result = new double[4][];
            // Fundamental and overtones for felt keys, plucked strings, bells and a soft pad.
            double[][] weights = { new[] {1.0,.38,.16,.05}, new[] {1.0,.26,.24,.14,.08},
                new[] {1.0,.07,.29,.02,.08}, new[] {1.0,.16,.06} };
            for (int voice = 0; voice < weights.Length; ++voice) {
                double[] table = result[voice] = new double[2048];
                for (int i = 0; i < table.Length; ++i)
                    for (int h = 0; h < weights[voice].Length; ++h)
                        table[i] += .75 * weights[voice][h] * Math.Sin(2 * Math.PI * i * (h + 1) / table.Length);
            }
            return result;
        }

        private static short[] Compose(int track) {
            int bpm = new[] {76,88,68}[track];
            double step = 30.0 / bpm;
            int steps = melodies[track][0].Length;
            double bar = steps * step;
            float[] mix = new float[(int)Math.Round(8 * bar * SampleRate)];
            for (int b = 0; b < 8; ++b) {
                double start = b * bar;
                int[] chord = chords[track][b];
                int[] melody = melodies[track][b];
                for (int s = 0; s < steps; ++s) {
                    if (melody[s] <= 0) continue;
                    int duration = 1;
                    while (s + duration < steps && melody[s + duration] == -1) duration++;
                    Note(mix, start + s * step, (duration - .08) * step, melody[s], track, .145);
                }
                Note(mix, start, bar * .83, chord[0], 3, .080);
                if (track == 0) {
                    for (int j = 0; j < 4; ++j)
                        Note(mix, start + (j * 2 + 1) * step, 1.65 * step, chord[1 + j % 3], 0, .068);
                } else if (track == 1) {
                    for (int beat = 1; beat <= 2; ++beat) {
                        Note(mix, start + beat * 2 * step, 1.8 * step, chord[2], 1, .073);
                        Note(mix, start + beat * 2 * step + .025, 1.65 * step, chord[3], 1, .060);
                    }
                } else {
                    for (int j = 1; j < chord.Length; ++j)
                        Note(mix, start + .08 * j, bar * .88, chord[j], 3, .042);
                    Note(mix, start + 5.5 * step, 1.9 * step, chord[1] + 12, 2, .045);
                }
            }
            short[] pcm = new short[mix.Length];
            for (int i = 0; i < pcm.Length; ++i) {
                // Eight milliseconds at the seam prevent clicks on strict hardware loops.
                double edge = Math.Min(1, Math.Min(i, pcm.Length - i - 1) / (SampleRate * .008));
                pcm[i] = (short)(Math.Max(-1, Math.Min(1, mix[i])) * 32767 * edge);
            }
            return pcm;
        }

        private static void Note(float[] mix, double start, double seconds, int pitch, int voice, double gain) {
            double[] table = waves[voice];
            int first = (int)Math.Round(start * SampleRate);
            int count = Math.Min((int)(seconds * SampleRate), mix.Length - first);
            double advance = table.Length * 440 * Math.Pow(2, (pitch - 69) / 12.0) / SampleRate;
            double phase = 0, envelope = 1;
            double decaySeconds = voice == 1 ? .57 : voice == 2 ? .98 : voice == 0 ? 1.15 : 4;
            double decay = Math.Exp(-1.0 / (decaySeconds * SampleRate));
            int attack = (int)(SampleRate * (voice == 3 ? .145 : .012));
            int release = (int)(SampleRate * (voice == 3 ? .23 : .07));
            for (int i = 0; i < count; ++i) {
                double gate = Math.Min(1.0, Math.Min((double)i / attack, (double)(count - i - 1) / release));
                mix[first + i] += (float)(table[(int)phase] * gain * envelope * gate);
                envelope *= decay;
                phase += advance;
                if (phase >= table.Length) phase -= table.Length;
            }
        }
    }
}
