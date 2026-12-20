using System;
using System.IO;
using System.Text;
using Game.Core.Kernel;
using Game.Core.Save;

namespace Game.Infrastructure.Save
{
    /// <summary>
    /// Grava e lê saves em disco com escrita atômica: grava em <c>.tmp</c>, força ida ao disco
    /// e só então substitui o arquivo, mantendo o anterior como <c>.bak</c>. Se o principal
    /// estiver corrompido, a leitura tenta o backup.
    /// </summary>
    public sealed class FileSaveStore
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly JsonSaveSerializer _serializer;
        private readonly ISimulationLogger _logger;

        public FileSaveStore(JsonSaveSerializer serializer, ISimulationLogger logger = null)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        public void Write(string path, SaveGame save)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Caminho obrigatório.", nameof(path));
            string json = _serializer.Serialize(save);

            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            string tmp = path + ".tmp";
            string bak = path + ".bak";

            byte[] bytes = Utf8NoBom.GetBytes(json);
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            // Confere o que foi gravado antes de substituir o save bom.
            _serializer.Deserialize(File.ReadAllText(tmp, Utf8NoBom));

            if (File.Exists(path)) File.Replace(tmp, path, bak, ignoreMetadataErrors: true);
            else File.Move(tmp, path);

            _logger.Info($"[Save] Gravado {path} ({bytes.Length} bytes).");
        }

        public SaveGame Read(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Caminho obrigatório.", nameof(path));
            string bak = path + ".bak";

            if (File.Exists(path))
            {
                try
                {
                    return _serializer.Deserialize(File.ReadAllText(path, Utf8NoBom));
                }
                catch (SaveFormatException ex) when (File.Exists(bak))
                {
                    _logger.Warning($"[Save] {path} inválido ({ex.Message}). Tentando backup.");
                }
            }
            else if (!File.Exists(bak))
            {
                throw new FileNotFoundException("Save não encontrado.", path);
            }

            var restored = _serializer.Deserialize(File.ReadAllText(bak, Utf8NoBom));
            _logger.Warning($"[Save] Carregado do backup {bak}.");
            return restored;
        }
    }
}
