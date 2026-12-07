using System;
using System.Text;
using UnityEngine;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// Unity 2020.3.49f1 uyumlu hafif 16-bit PCM WAV kodlayıcı ve çözücü.
    /// Kalıcı disk dosyası oluşturmaz; yalnızca bellekte çalışır.
    /// </summary>
    public static class WavUtility
    {
        public static bool HasAudibleSignal(float[] samples, int count, float minPeak = 0.008f)
        {
            if (samples == null || count <= 0) return false;
            int limit = Mathf.Min(count, samples.Length);
            float peak = 0f;
            for (int i = 0; i < limit; i++)
            {
                float abs = Mathf.Abs(samples[i]);
                if (abs > peak)
                {
                    peak = abs;
                    if (peak >= minPeak) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Yalnızca gerçekten kaydedilmiş mono örnekleri 16-bit PCM RIFF/WAVE bayt dizisine dönüştürür.
        /// </summary>
        public static byte[] EncodeMono16BitWav(float[] samples, int sampleCount, int sampleRate)
        {
            if (samples == null || sampleCount <= 0)
            {
                return null;
            }

            int count = Mathf.Min(sampleCount, samples.Length);
            int dataSize = count * 2;
            byte[] wav = new byte[44 + dataSize];

            // RIFF header
            WriteAscii(wav, 0, "RIFF");
            WriteInt32(wav, 4, 36 + dataSize);
            WriteAscii(wav, 8, "WAVE");

            // fmt chunk
            WriteAscii(wav, 12, "fmt ");
            WriteInt32(wav, 16, 16);
            WriteInt16(wav, 20, 1); // PCM
            WriteInt16(wav, 22, 1); // Mono
            WriteInt32(wav, 24, sampleRate);
            WriteInt32(wav, 28, sampleRate * 2);
            WriteInt16(wav, 32, 2);
            WriteInt16(wav, 34, 16);

            // data chunk
            WriteAscii(wav, 36, "data");
            WriteInt32(wav, 40, dataSize);

            int offset = 44;
            for (int i = 0; i < count; i++)
            {
                float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(clamped * 32767f);
                wav[offset++] = (byte)(pcm & 0xFF);
                wav[offset++] = (byte)((pcm >> 8) & 0xFF);
            }

            return wav;
        }

        /// <summary>
        /// Dönen RIFF/WAVE verisini doğrular; ham 16-bit PCM gelirse resmi örnek hızıyla güvenli biçimde AudioClip'e çevirir.
        /// </summary>
        public static AudioClip DecodeWavOrPcmToAudioClip(byte[] bytes, int fallbackSampleRate, int fallbackChannels, string clipName)
        {
            if (bytes == null || bytes.Length < 16)
            {
                return null;
            }

            int sampleRate = fallbackSampleRate > 0 ? fallbackSampleRate : 24000;
            int channels = fallbackChannels > 0 ? fallbackChannels : 1;
            int bitsPerSample = 16;
            int dataOffset = 0;
            int dataSize = bytes.Length;

            bool isRiffWave = bytes.Length >= 44 &&
                              bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
                              bytes[8] == 'W' && bytes[9] == 'A' && bytes[10] == 'V' && bytes[11] == 'E';

            if (isRiffWave)
            {
                bool foundFmt = false;
                bool foundData = false;
                int pos = 12;

                while (pos + 8 <= bytes.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(bytes, pos, 4);
                    int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                    pos += 8;

                    if (chunkSize < 0 || pos + chunkSize > bytes.Length)
                    {
                        break;
                    }

                    if (chunkId == "fmt " && chunkSize >= 16)
                    {
                        short audioFormat = BitConverter.ToInt16(bytes, pos);
                        if (audioFormat != 1)
                        {
                            return null; // Yalnızca doğrulanmış 16-bit PCM desteklenir
                        }
                        channels = BitConverter.ToInt16(bytes, pos + 2);
                        sampleRate = BitConverter.ToInt32(bytes, pos + 4);
                        bitsPerSample = BitConverter.ToInt16(bytes, pos + 14);
                        foundFmt = true;
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = pos;
                        dataSize = chunkSize;
                        foundData = true;
                        break;
                    }

                    pos += chunkSize + (chunkSize & 1);
                }

                if (!foundFmt || !foundData || bitsPerSample != 16 || channels < 1 || channels > 2 || sampleRate < 8000 || sampleRate > 48000)
                {
                    return null;
                }
            }

            int totalSamples = dataSize / 2;
            int samplesPerChannel = totalSamples / channels;
            if (samplesPerChannel <= 0)
            {
                return null;
            }

            float[] floatData = new float[totalSamples];
            int byteIdx = dataOffset;
            for (int i = 0; i < totalSamples; i++)
            {
                short sample = (short)(bytes[byteIdx] | (bytes[byteIdx + 1] << 8));
                floatData[i] = sample / 32768f;
                byteIdx += 2;
            }

            AudioClip clip = AudioClip.Create(clipName, samplesPerChannel, channels, sampleRate, false);
            clip.SetData(floatData, 0);
            return clip;
        }

        private static void WriteAscii(byte[] buffer, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                buffer[offset + i] = (byte)text[i];
            }
        }

        private static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset + 0] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteInt16(byte[] buffer, int offset, short value)
        {
            buffer[offset + 0] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }
    }
}
