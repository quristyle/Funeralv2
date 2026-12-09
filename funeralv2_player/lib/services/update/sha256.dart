import 'dart:io';
import 'dart:typed_data';

/// 추가 의존성 없이 대용량 설치 파일(APK·ZIP·DEB)을 스트리밍으로 검증하기 위한
/// 순수 Dart FIPS 180-4 SHA-256 구현.
class Sha256Hasher {
  static const List<int> _k = <int>[
    0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5,
    0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
    0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3,
    0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
    0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc,
    0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
    0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7,
    0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
    0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13,
    0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
    0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3,
    0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
    0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5,
    0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
    0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208,
    0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
  ];

  final Uint32List _h = Uint32List.fromList(const <int>[
    0x6a09e667,
    0xbb67ae85,
    0x3c6ef372,
    0xa54ff53a,
    0x510e527f,
    0x9b05688c,
    0x1f83d9ab,
    0x5be0cd19,
  ]);
  final Uint32List _w = Uint32List(64);
  final Uint8List _buffer = Uint8List(64);
  int _bufferLength = 0;
  int _totalBytes = 0;
  bool _closed = false;

  void add(List<int> data) {
    if (_closed) {
      throw StateError('Sha256Hasher is already finalized.');
    }
    var offset = 0;
    final length = data.length;
    _totalBytes += length;

    if (_bufferLength > 0) {
      final needed = 64 - _bufferLength;
      final take = length < needed ? length : needed;
      for (var i = 0; i < take; i++) {
        _buffer[_bufferLength + i] = data[i];
      }
      _bufferLength += take;
      offset += take;
      if (_bufferLength == 64) {
        _compress(_buffer, 0);
        _bufferLength = 0;
      }
    }

    while (offset + 64 <= length) {
      _compress(data, offset);
      offset += 64;
    }

    if (offset < length) {
      final rem = length - offset;
      for (var i = 0; i < rem; i++) {
        _buffer[i] = data[offset + i];
      }
      _bufferLength = rem;
    }
  }

  /// 소문자 64자리 16진수 SHA-256 다이제스트를 반환한다.
  String digestHex() {
    if (!_closed) {
      _closed = true;
      final bitLength = _totalBytes * 8;
      _buffer[_bufferLength++] = 0x80;

      if (_bufferLength > 56) {
        for (var i = _bufferLength; i < 64; i++) {
          _buffer[i] = 0;
        }
        _compress(_buffer, 0);
        _bufferLength = 0;
      }

      for (var i = _bufferLength; i < 56; i++) {
        _buffer[i] = 0;
      }

      final highBits = (bitLength >>> 32) & 0xffffffff;
      final lowBits = bitLength & 0xffffffff;
      _buffer[56] = (highBits >>> 24) & 0xff;
      _buffer[57] = (highBits >>> 16) & 0xff;
      _buffer[58] = (highBits >>> 8) & 0xff;
      _buffer[59] = highBits & 0xff;
      _buffer[60] = (lowBits >>> 24) & 0xff;
      _buffer[61] = (lowBits >>> 16) & 0xff;
      _buffer[62] = (lowBits >>> 8) & 0xff;
      _buffer[63] = lowBits & 0xff;
      _compress(_buffer, 0);
      _bufferLength = 0;
    }

    final sb = StringBuffer();
    for (var i = 0; i < 8; i++) {
      sb.write(_h[i].toRadixString(16).padLeft(8, '0'));
    }
    return sb.toString();
  }

  void _compress(List<int> block, int offset) {
    for (var i = 0; i < 16; i++) {
      final j = offset + i * 4;
      _w[i] = ((block[j] & 0xff) << 24) |
          ((block[j + 1] & 0xff) << 16) |
          ((block[j + 2] & 0xff) << 8) |
          (block[j + 3] & 0xff);
    }

    for (var i = 16; i < 64; i++) {
      final w15 = _w[i - 15];
      final w2 = _w[i - 2];
      final s0 = _rotr(w15, 7) ^ _rotr(w15, 18) ^ (w15 >>> 3);
      final s1 = _rotr(w2, 17) ^ _rotr(w2, 19) ^ (w2 >>> 10);
      _w[i] = (_w[i - 16] + s0 + _w[i - 7] + s1) & 0xffffffff;
    }

    var a = _h[0];
    var b = _h[1];
    var c = _h[2];
    var d = _h[3];
    var e = _h[4];
    var f = _h[5];
    var g = _h[6];
    var h = _h[7];

    for (var i = 0; i < 64; i++) {
      final s1 = _rotr(e, 6) ^ _rotr(e, 11) ^ _rotr(e, 25);
      final ch = (e & f) ^ ((~e & 0xffffffff) & g);
      final temp1 = (h + s1 + ch + _k[i] + _w[i]) & 0xffffffff;
      final s0 = _rotr(a, 2) ^ _rotr(a, 13) ^ _rotr(a, 22);
      final maj = (a & b) ^ (a & c) ^ (b & c);
      final temp2 = (s0 + maj) & 0xffffffff;

      h = g;
      g = f;
      f = e;
      e = (d + temp1) & 0xffffffff;
      d = c;
      c = b;
      b = a;
      a = (temp1 + temp2) & 0xffffffff;
    }

    _h[0] = (_h[0] + a) & 0xffffffff;
    _h[1] = (_h[1] + b) & 0xffffffff;
    _h[2] = (_h[2] + c) & 0xffffffff;
    _h[3] = (_h[3] + d) & 0xffffffff;
    _h[4] = (_h[4] + e) & 0xffffffff;
    _h[5] = (_h[5] + f) & 0xffffffff;
    _h[6] = (_h[6] + g) & 0xffffffff;
    _h[7] = (_h[7] + h) & 0xffffffff;
  }

  static int _rotr(int x, int n) => ((x >>> n) | (x << (32 - n))) & 0xffffffff;

  /// 바이트 배열의 SHA-256 16진수 해시를 계산한다.
  static String hashBytes(List<int> bytes) {
    final hasher = Sha256Hasher()..add(bytes);
    return hasher.digestHex();
  }

  /// 파일을 스트리밍으로 읽어 SHA-256 16진수 해시를 계산한다.
  static Future<String> hashFile(File file) async {
    final hasher = Sha256Hasher();
    await for (final chunk in file.openRead()) {
      hasher.add(chunk);
    }
    return hasher.digestHex();
  }
}
