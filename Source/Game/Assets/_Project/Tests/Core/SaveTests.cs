using System;
using System.IO;
using Game.Core.Config;
using Game.Core.Save;
using Game.Infrastructure.Save;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class SaveTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "fiscal-tycoon-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
        }

        private static string Snapshot(Simulation sim) =>
            new JsonSaveSerializer().Serialize(new SaveGame { State = sim.State });

        [Test]
        public void SaveThenLoad_ContinuesExactlyLikeUninterruptedRun()
        {
            var config = new SimulationConfig();

            var continuous = new Simulation(NewGameFactory.Create(config, 2024, "Fiscal Tech", "Fundador"), config);
            continuous.AdvanceDays(200);

            var first = new Simulation(NewGameFactory.Create(config, 2024, "Fiscal Tech", "Fundador"), config);
            first.AdvanceDays(90);

            var store = new FileSaveStore(new JsonSaveSerializer());
            string path = Path.Combine(_dir, "slot1.json");
            store.Write(path, new SaveGame { GameVersion = "test", State = first.State });

            var resumed = new Simulation(store.Read(path).State, config);
            resumed.AdvanceDays(110);

            Assert.That(Snapshot(resumed), Is.EqualTo(Snapshot(continuous)));
        }

        [Test]
        public void Write_KeepsPreviousSaveAsBackup_AndReadFallsBackWhenMainIsCorrupt()
        {
            var config = new SimulationConfig();
            var sim = new Simulation(NewGameFactory.Create(config, 1, "Fiscal Tech", "Fundador"), config);
            var store = new FileSaveStore(new JsonSaveSerializer());
            string path = Path.Combine(_dir, "slot.json");

            store.Write(path, new SaveGame { State = sim.State });
            long firstMinutes = sim.State.NowMinutes;
            sim.AdvanceDays(3);
            store.Write(path, new SaveGame { State = sim.State });

            Assert.That(File.Exists(path + ".bak"), Is.True);
            Assert.That(File.Exists(path + ".tmp"), Is.False);

            File.WriteAllText(path, "{ corrompido");
            var restored = store.Read(path);
            Assert.That(restored.State.NowMinutes, Is.EqualTo(firstMinutes));
        }

        [Test]
        public void Read_MissingFileThrowsFileNotFound()
        {
            var store = new FileSaveStore(new JsonSaveSerializer());
            Assert.Throws<FileNotFoundException>(() => store.Read(Path.Combine(_dir, "nao-existe.json")));
        }

        [Test]
        public void Deserialize_RejectsFutureSchemaVersion()
        {
            var json = "{ \"SchemaVersion\": 999, \"State\": {} }";
            var ex = Assert.Throws<SaveFormatException>(() => new JsonSaveSerializer().Deserialize(json));
            Assert.That(ex.Message, Does.Contain("mais nova"));
        }

        [Test]
        public void Deserialize_RejectsMissingVersionAndInvalidJson()
        {
            var serializer = new JsonSaveSerializer();
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize("{ \"State\": {} }"));
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize("não é json"));
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(""));
        }

        [Test]
        public void Deserialize_RejectsInvalidState()
        {
            var config = new SimulationConfig();
            var state = NewGameFactory.Create(config, 1, "Fiscal Tech", "Fundador");
            state.Reputation = 500;
            var json = new JsonSaveSerializer().Serialize(new SaveGame { State = state });
            Assert.Throws<SaveFormatException>(() => new JsonSaveSerializer().Deserialize(json));
        }
    }
}
