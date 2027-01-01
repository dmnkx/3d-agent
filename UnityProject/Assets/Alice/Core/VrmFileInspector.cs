using System;
using System.IO;

namespace Alice.Core
{
    public enum VrmFileProblem
    {
        None,
        NotFound,
        UnsupportedExtension,
        TooLarge,
        NotGlb,
        Truncated,
    }

    /// <summary>외부 파일을 로더에 넘기기 전에 확장자, 크기, GLB 헤더를 검사한다.</summary>
    public static class VrmFileInspector
    {
        public const long DefaultMaxBytes = 512L * 1024 * 1024;
        private const int HeaderBytes = 12;
        private const uint GlbMagic = 0x46546C67; // "glTF"
        private const uint GlbVersion = 2;

        public static VrmFileProblem Inspect(string path, long maxBytes = DefaultMaxBytes)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return VrmFileProblem.NotFound;
            if (!string.Equals(Path.GetExtension(path), ".vrm", StringComparison.OrdinalIgnoreCase))
                return VrmFileProblem.UnsupportedExtension;

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > maxBytes) return VrmFileProblem.TooLarge;
                if (stream.Length < HeaderBytes) return VrmFileProblem.NotGlb;

                using (var reader = new BinaryReader(stream))
                {
                    if (reader.ReadUInt32() != GlbMagic || reader.ReadUInt32() != GlbVersion)
                        return VrmFileProblem.NotGlb;
                    return reader.ReadUInt32() > stream.Length ? VrmFileProblem.Truncated : VrmFileProblem.None;
                }
            }
        }

        public static string Describe(VrmFileProblem problem)
        {
            switch (problem)
            {
                case VrmFileProblem.None: return "정상";
                case VrmFileProblem.NotFound: return "파일을 찾을 수 없습니다.";
                case VrmFileProblem.UnsupportedExtension: return ".vrm 파일만 불러올 수 있습니다.";
                case VrmFileProblem.TooLarge: return "파일이 너무 큽니다.";
                case VrmFileProblem.NotGlb: return "VRM 형식이 아닙니다.";
                case VrmFileProblem.Truncated: return "파일이 중간에 잘렸습니다.";
                default: throw new ArgumentOutOfRangeException(nameof(problem));
            }
        }
    }
}
