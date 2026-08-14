using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using TimeTrack.Interfaces;
using TimeTrack.Services;

namespace TimeTrack.Tests
{
    internal class FakeClock
    {
        private DateTime _now;
        public FakeClock(DateTime initial) => _now = initial;
        public DateTime Now() => _now;
        public void Advance(TimeSpan ts) => _now = _now.Add(ts);
    }

    internal class FakeStorage : IStorageService
    {
        public System.Threading.Tasks.Task SalvarAsync(TimeEntry entry)
        {
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }

    internal class FakeIdleDetector : IIdleDetector
    {
        public uint GetIdleTime() => 0;
    }

    [TestFixture]
    public class SessionTimerTests
    {
        [Test]
        public void SessionTimer_Start_Pause_Resume_End_ComputesCorrectDurations()
        {
            var start = new DateTime(2026, 6, 1, 8, 0, 0);
            var clock = new FakeClock(start);
            var timer = new SessionTimer(clock.Now);

            timer.Start(); // t = 08:00
            clock.Advance(TimeSpan.FromMinutes(10)); // work 10m
            timer.PauseManual(); // pause at 08:10

            clock.Advance(TimeSpan.FromMinutes(5)); // paused 5m
            timer.Resume(); // resume at 08:15

            clock.Advance(TimeSpan.FromMinutes(20)); // work 20m

            var tempoParado = timer.GetPauseAccumulated();
            var entry = timer.End("user","proj", false);

            Assert.AreEqual(TimeSpan.FromMinutes(30), entry.Duracao, "Duracao deve ser soma dos períodos de trabalho (10+20)");
            Assert.AreEqual(TimeSpan.FromMinutes(5), tempoParado, "Tempo de pausa acumulado deve ser 5 minutos");
        }

        [Test]
        public void SessionTimer_PauseByInactivity_UsesProvidedPauseStart()
        {
            var start = new DateTime(2026, 6, 1, 9, 0, 0);
            var clock = new FakeClock(start);
            var timer = new SessionTimer(clock.Now);

            timer.Start(); // 09:00
            clock.Advance(TimeSpan.FromMinutes(15)); // work 15m

            // simulate inactivity detected: user returned at 09:40 but inactivity started at 09:25
            DateTime inicioRealPausa = start.AddMinutes(25);
            timer.PauseByInactivity(inicioRealPausa);

            // now advance to 09:40 and end
            clock.Advance(TimeSpan.FromMinutes(40));

            var tempoParado = timer.GetPauseAccumulated();
            var entry = timer.End("user","proj", false);

            // work should be from 09:00 to 09:25 => 25 minutes
            Assert.AreEqual(TimeSpan.FromMinutes(25), entry.Duracao);
            // pause accumulated should be time between 09:25 and 09:55 => 30 minutes
            Assert.AreEqual(TimeSpan.FromMinutes(30), tempoParado);
        }

        [Test]
        [Apartment(ApartmentState.STA)]
        public void Form1_Start_KeepMeetingButtonEnabled()
        {
            using (var form = new Form1(new FakeStorage(), new FakeIdleDetector()))
            {
                var txtProjeto = (TextBox)typeof(Form1)
                    .GetField("txtProjeto", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(form);

                txtProjeto.Text = "Projeto A";

                typeof(Form1)
                    .GetMethod("btnStart_Click", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(form, new object[] { null, EventArgs.Empty });

                Assert.IsTrue((bool)typeof(Form1)
                    .GetField("btnMeeting", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(form)
                    .GetType()
                    .GetProperty("Enabled")
                    .GetValue(typeof(Form1).GetField("btnMeeting", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form)));
            }
        }
    }
}
