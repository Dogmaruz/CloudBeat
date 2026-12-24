using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // The existing score supplies just the contact count. The input timings, including
    // corrections to early releases and extra checkpoints, all come from the recording.
    internal static class FirstIslandPhrasing
    {
        [Serializable] public sealed class Metrics
        {
            public int contacts, supports, holds, follows, bigJumps, moving, shortFlights, fastWide, longestFastRun;
            public int fullRangeLeft, fullRangeRight;
            public int vocalMarkers, vocalMatches, broadMarkers, broadMatches, scoredContacts, perfectScore;
            public float shortestFlightMs, fastestLaneChange;
        }

        static double[] Attacks(PcmVocalAnalysis.Evidence voice, double end) =>
            voice.vocalAttackTimes.Where((t, i) => t >= 0 && t <= end && voice.vocalAttackConfidence[i] >= .60)
                .OrderBy(t => t).ToArray();

        static int Match(double[] contacts, double[] targets)
        {
            int i = 0, j = 0, hits = 0;
            while (i < contacts.Length && j < targets.Length)
            {
                if (contacts[i] < targets[j] - .065) ++i;
                else if (targets[j] < contacts[i] - .065) ++j;
                else { ++hits; ++i; ++j; }
            }
            return hits;
        }

        public static Metrics Measure(Beatmap map, PcmVocalAnalysis.Evidence voice, PcmSpectralAnalysis.Result mix)
        {
            var nodes = map.segments.Skip(1).Take(map.segments.Length - 2).ToArray();
            var times = map.elements.Skip(1).Take(map.elements.Length - 2)
                .SelectMany(e => new[] { e.audioTime }.Concat(e.holdTicks.Skip(1).Select(t => t.audioTime))).ToArray();
            if (!times.Select(t => (int)Math.Round(t * map.sampleRate))
                    .SequenceEqual(map.events.Where(e => e.command == 0).Select(e => e.mStartSample)) ||
                map.events.Last().command != 100 || times.Length != map.events.Length - 1)
                throw new InvalidDataException("Contacts disagree with native score samples.");
            double finish = map.segments.Last().audioTime;
            var vocals = Attacks(voice, finish);
            var broad = mix.broadAttacks.Where(t => t <= finish).ToArray();
            var score = new ComboScore();
            // HitPad also calls AwardNote for the closing FinishJump. Exclude it
            // from music alignment, include it in the actual perfect-run ceiling.
            foreach (var _ in map.events) score.Apply(true);
            var r = new Metrics {
                contacts = times.Length, supports = nodes.Length, scoredContacts = map.events.Length, perfectScore = score.Value,
                holds = nodes.Count(s => s.kind == "Hold"), follows = nodes.Count(s => s.kind == "Follow"),
                bigJumps = nodes.Count(s => s.kind == "BigJump"), moving = nodes.Count(s => s.motion.updateType == 3),
                fullRangeLeft = nodes.Count(s => s.motion.updateType == 0 && s.x <= -IslandChartAuthoring.LaneLimit + .00001f),
                fullRangeRight = nodes.Count(s => s.motion.updateType == 0 && s.x >= IslandChartAuthoring.LaneLimit - .00001f),
                vocalMarkers = vocals.Length, vocalMatches = Match(times, vocals),
                broadMarkers = broad.Length, broadMatches = Match(times, broad), shortestFlightMs = float.MaxValue
            };
            int run = 0;
            for (int i = 1; i < nodes.Length; ++i)
            {
                float gap = (float)(nodes[i].audioTime - nodes[i - 1].endAudioTime);
                float dx = Math.Abs(ChartRouteComposer.LandingX(map.elements[nodes[i].sourceIndex]) -
                    ChartRouteComposer.LandingX(map.elements[nodes[i - 1].elementIndices.Last()]));
                r.shortestFlightMs = Math.Min(r.shortestFlightMs, gap * 1000);
                r.fastestLaneChange = Math.Max(r.fastestLaneChange, dx / gap);
                if (gap >= .23f) { run = 0; continue; }
                ++r.shortFlights;
                if (dx > .5f) ++r.fastWide;
                r.longestFastRun = Math.Max(r.longestFastRun, ++run);
            }
            return r;
        }

        public static Beatmap Compile(Beatmap source, AudioChartGenerator.Options options,
            PcmVocalAnalysis.Evidence voice, PcmSpectralAnalysis.Result mix, int budget)
        {
            var cues = new List<MusicalCue>();
            var ticks = new List<double>();
            foreach (var s in source.segments.Skip(1).Take(source.segments.Length - 2))
            {
                if (s.kind == "Hold" && s.duration < .18)
                {
                    // Reconstruct rapid ornaments before the shared physical grouping pass.
                    foreach (var t in s.holdTicks)
                        cues.Add(new MusicalCue { time = t.audioTime, endTime = t.audioTime, kind = "Jump" });
                    continue;
                }
                cues.Add(new MusicalCue {
                    kind = s.kind, time = s.audioTime, endTime = s.endAudioTime,
                    points = s.path.Select(p => new MusicalPoint { time = p.audioTime, lane = p.x }).ToArray()
                });
                if (s.kind == "Hold") ticks.AddRange(s.holdTicks.Skip(1).Take(s.holdTicks.Length - 2).Select(t => t.audioTime));
            }
            var vocals = Attacks(voice, source.segments.Last().audioTime);
            bool Near(double[] list, double time, double tolerance) => list.Any(t => Math.Abs(t - time) <= tolerance);
            // A short, two-point Hold can end too close to the next landing. Prefer a
            // measured onset at both ends, with the second confirmed by the voice.
            int corrected = 0;
            for (int i = 1; i + 1 < cues.Count; ++i)
            {
                var c = cues[i];
                if (c.kind != "Hold" || cues[i + 1].time - c.endTime >= .16 ||
                    ticks.Any(t => t > c.time && t < c.endTime)) continue;
                var pair = (from a in mix.accents where Math.Abs(a - c.time) <= .045 && a - cues[i - 1].endTime >= .19
                            from b in mix.accents where b - a >= .18 && b <= c.endTime && c.endTime - b <= .16 &&
                                cues[i + 1].time - b >= .19 && Near(vocals, b, .045)
                            orderby Math.Abs(c.time - a) + Math.Abs(c.endTime - b) select new { a, b }).FirstOrDefault();
                if (pair == null) throw new InvalidDataException("No measured safe Hold release at " + c.time);
                c.time = pair.a;
                c.endTime = pair.b;
                ++corrected;
            }

            int difference = source.events.Length - 1 - budget;
            if (difference > 0)
            {
                // Prefer removing a weak accompaniment subdivision from a crowded run.
                // Do not touch vocal attacks, the five opening notes or fixed gestures.
                for (int pass = 0; pass < difference; ++pass)
                {
                    var choice = Enumerable.Range(5, cues.Count - 6)
                        .Where(i => cues[i - 1].kind == "Jump" && cues[i].kind == "Jump" && cues[i + 1].kind == "Jump" &&
                            cues[i + 1].time - cues[i - 1].time <= .95 && cues[i].time - cues[i - 1].time >= .17 &&
                            cues[i + 1].time - cues[i].time >= .17 && !Near(vocals, cues[i].time, .08))
                        .OrderBy(i => (Near(mix.broadAttacks, cues[i].time, .065) ? 1 : 0) +
                            (Near(mix.accents, cues[i].time, .065) ? .4 : 0) + cues[i + 1].time - cues[i - 1].time)
                        .FirstOrDefault();
                    if (choice == 0) throw new InvalidDataException("Cannot preserve score without removing a vocal accent.");
                    cues.RemoveAt(choice);
                }
            }
            else if (difference < 0)
            {
                // Bring back an actual offbeat under a single gesture. The new contact
                // is a checkpoint, so it never adds another independent landing.
                var pairs = (from i in Enumerable.Range(5, cues.Count - 6)
                             let a = cues[i] let b = cues[i + 1]
                             where a.kind == "Jump" && b.kind == "Jump" && a.time - cues[i - 1].endTime >= .189
                             from t in mix.accents
                             where t - a.time >= .18 && t - a.time <= .30 && b.time - t >= .189 && b.time - t <= .30
                             orderby Near(vocals, t, .065) descending, Near(mix.broadAttacks, t, .045) descending,
                                 Math.Abs(t * 2 - a.time - b.time)
                             select new { i, t }).ToArray();
                int restored = 0;
                var additions = new HashSet<MusicalCue>();
                foreach (var pair in pairs)
                {
                    var a = cues[pair.i];
                    if (a.kind != "Jump" || pair.t - cues[pair.i - 1].endTime < .37) continue;
                    a.kind = "Hold";
                    a.endTime = pair.t;
                    additions.Add(a);
                    if (++restored == -difference) break;
                }
                if (restored != -difference) throw new InvalidDataException("Insufficient supported offbeats to preserve score.");
                // Back-to-back ornamental pairs can leave too little terrain for the
                // two rounded caps and the slope transition. Play the four measured
                // contacts on one support unless the second pair starts a vocal phrase.
                double beat = source.tempoSections[0].samplesPerBeat / source.sampleRate;
                for (int i = 1; i < cues.Count; ++i)
                {
                    var a = cues[i - 1]; var b = cues[i];
                    if (!additions.Contains(a) || !additions.Contains(b) || b.time - a.endTime > .6 * beat ||
                        b.endTime - a.time > 1.65 * beat || Near(vocals, b.time, .065)) continue;
                    ticks.Add(a.endTime);
                    ticks.Add(b.time);
                    a.endTime = b.endTime;
                    cues.RemoveAt(i--);
                }
            }
            var score = new MusicalScore {
                id = source.id, sampleRate = source.sampleRate, audioDuration = source.audio.declaredLengthSeconds,
                sourceSha256 = source.audio.rawSha256, cues = cues.ToArray(), beats = ticks.OrderBy(t => t).ToArray(),
                bpm = 60 * source.sampleRate / source.tempoSections[0].samplesPerBeat
            };
            var map = MusicalChartCompiler.Compile(score, options, score.sampleRate, score.audioDuration);
            map.tempoSections = source.tempoSections;
            map.audio = source.audio;
            map.catalog = source.catalog;
            map.sourceMapBundle = source.sourceMapBundle + "+island-score-v1";
            map.sourceMapBundleSha256 = source.sourceMapBundleSha256;
            map.timing = source.timing;
            map.normalizationNotes = source.normalizationNotes.Where(n => !n.StartsWith("Playable ornament report:") &&
                !n.StartsWith("Route policy:")).Concat(new[] {
                $"Island score: {budget} playable contacts. Removed {Math.Max(0, difference)} backing attacks, " +
                $"restored {Math.Max(0, -difference)} measured offbeats as checkpoints, corrected {corrected} short releases."
            }).ToArray();
            map = PcmPlayablePhraseGrouping.Apply(map, new PcmPlayablePhraseGrouping.Settings {
                worldDistanceScale = options.playableWorldDistanceScale, lateralScale = options.playableLateralScale,
                minimumSeparation = options.playableMinimumSeparation, minimumHoldSeparation = options.playableHoldMinimumSeparation
            }, voice).Map;
            ChartRouteComposer.Apply(map);
            AudioChartGeneratorValidation.ValidateMap(map);
            if (map.events.Length != budget + 1) throw new InvalidDataException("Score budget changed in compilation.");
            return map;
        }

        static float StepLimit(double gap) => Math.Min(ChartRouteComposer.MaxLateralShift(gap),
            gap < .23 ? .45f : (float)Math.Min(1.15, gap * 2.8));

        // Find a reachable sequence close to the composer's phrases. The cost of
        // moving across a lane depends on flight time, including the exit of a Hold.
        public static void SetLanes(Beatmap map, IslandRoute route, IslandDynamicSupportSpacing.Settings settings)
        {
            var nodes = map.segments;
            var choices = new float[nodes.Length][];
            var parent = new int[nodes.Length][];
            double[] cost = { 0 };
            choices[0] = new[] { 0f };
            for (int i = 1; i < nodes.Length; ++i)
            {
                var a = nodes[i - 1]; var b = nodes[i];
                double gap = b.audioTime - a.endAudioTime;
                float desired = ChartRouteComposer.LandingX(map.elements[b.sourceIndex]);
                int limit = i < 4 || i == nodes.Length - 1 ? 0 : i == 4 ? 5 : i == 5 ? 10 : 26;
                var lanes = choices[i] = b.kind == "Follow" ? new[] { desired } :
                    Enumerable.Range(-limit, 2 * limit + 1).Select(k => k * .05f).ToArray();
                var back = parent[i] = new int[lanes.Length];
                var next = Enumerable.Repeat(double.PositiveInfinity, lanes.Length).ToArray();
                var from = route.Evaluate(settings.StartDistance + a.endZ * settings.DistanceScale);
                var to = route.Evaluate(settings.StartDistance + b.z * settings.DistanceScale);
                float width = 1.415f + (a.kind == "Hold" ? .065f : 0) + (b.kind == "Hold" ? .065f : 0);
                float step = StepLimit(gap);
                for (int j = 0; j < lanes.Length; ++j)
                {
                    float x = lanes[j];
                    var target = to.Position + to.Right * (x * settings.LateralScale);
                    for (int k = 0; k < cost.Length; ++k)
                    {
                        if (double.IsInfinity(cost[k])) continue;
                        var exit = a.kind == "Follow" ? map.elements[a.elementIndices.Last()].pos.x : choices[i - 1][k];
                        float delta = x - exit;
                        if (Math.Abs(delta) > step + .00001f) continue;
                        var diff = target - from.Position - from.Right * (exit * settings.LateralScale);
                        if (diff.x * diff.x + diff.z * diff.z < width * width) continue;
                        double trial = cost[k] + (x - desired) * (x - desired) + .015 * delta * delta / (gap * gap);
                        if (trial >= next[j]) continue;
                        next[j] = trial;
                        back[j] = k;
                    }
                }
                if (next.All(double.IsInfinity)) throw new InvalidDataException($"No full-size lane at {i} ({b.audioTime:F4}s).");
                cost = next;
            }
            int lane = 0;
            for (int i = nodes.Length - 1; i > 0; --i)
            {
                var s = nodes[i];
                var e = map.elements[s.sourceIndex];
                if (s.kind != "Follow")
                {
                    e.pos.x = s.x = choices[i][lane];
                    e.updateType = s.motion.updateType = e.msLeft = s.motion.msLeft = 0;
                }
                lane = parent[i][lane];
            }
            // The speed penalty can pull every outer accent a grid cell or two
            // inwards. Finish an already broad, unhurried approach at the actual
            // edge when both adjacent flights and the full-size disc still fit.
            for (int i = 6; i + 2 < nodes.Length; ++i)
            {
                var s = nodes[i];
                if ((s.kind != "Jump" && s.kind != "BigJump") || Math.Abs(s.x) < 1.14999f) continue;
                var previous = nodes[i - 1]; var next = nodes[i + 1];
                double approach = s.audioTime - previous.endAudioTime, departure = next.audioTime - s.endAudioTime;
                if (approach < .24 || previous.kind == "Follow" || next.kind == "Follow") continue;
                float edge = Math.Sign(s.x) * IslandChartAuthoring.LaneLimit;
                if (Math.Abs(edge - previous.x) > StepLimit(approach) + .00001f ||
                    Math.Abs(next.x - edge) > StepLimit(departure) + .00001f) continue;
                var e = map.elements[s.sourceIndex];
                e.pos.x = edge;
                if (IslandDynamicSupportSpacing.CanKeepRadius(route, settings, map.elements, e.sourceIndex,
                    IslandSupportSpacing.NativeJumpRadius)) s.x = edge;
                else e.pos.x = s.x;
            }
            // Keep the intended contact fixed when giving a round tile a sine motion.
            for (int i = 6; i + 1 < nodes.Length; ++i)
            {
                var s = nodes[i];
                if (s.kind != "Jump" || Math.Abs(s.x) > .95f || nodes[i - 1].kind != "Jump" ||
                    nodes[i + 1].kind != "Jump" || s.audioTime < 4 || s.audioTime > nodes.Last().audioTime - 3) continue;
                // A sine pad moves fastest around zero. On a quick same-lane
                // double tap keep the first landing still so its drift does not
                // suggest an unnecessary correction just before the second hit.
                if (Math.Abs(s.x)<.25f && Math.Abs(nodes[i+1].x-s.x)<=.20f &&
                    nodes[i+1].audioTime-s.endAudioTime<.25) continue;
                double beat = (s.audioTime * map.sampleRate - map.tempoSections[0].startSample) / map.tempoSections[0].samplesPerBeat;
                if (((int)Math.Round(beat * 2) & 3) > 1) continue;
                var e = map.elements[s.sourceIndex];
                e.pos.x = Mathf.Asin(s.x) * 5 / (2 * Mathf.PI);
                e.updateType = 3;
                e.msLeft = (int)Math.Floor(beat / 4) & 1;
                if (!IslandDynamicSupportSpacing.CanKeepRadius(route, settings, map.elements, e.sourceIndex, IslandSupportSpacing.NativeJumpRadius))
                {
                    e.pos.x = s.x;
                    e.updateType = e.msLeft = 0;
                }
                s.x = e.pos.x;
                s.motion.updateType = e.updateType;
                s.motion.msLeft = e.msLeft;
            }
            map.normalizationNotes = map.normalizationNotes.Concat(new[] {
                "Island phrasing: timed lateral transitions, three centered landings and fixed contact positions for moving tiles."
            }).ToArray();
        }
    }
}
