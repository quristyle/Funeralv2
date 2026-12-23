import 'dart:math' as math;

/// 입구 안내판의 줄별 카드 수. 층의 호실을 빠짐없이 한 화면에 채우고,
/// 남는 자리는 아랫줄이 덜 갖는다(가로 5개 → 3,2 · 세로 5개 → 2,2,1).
///
/// 가로가 긴 판은 줄 r 개에 줄마다 r+2 장까지(1줄 3 · 2줄 8 · 3줄 15),
/// 세로가 긴 판은 열 c 개에 2c+1 줄까지(1열 3 · 2열 10 · 3열 21) 싣는다.
List<int> entranceRowCounts(int count, {required bool portrait}) {
  if (count <= 0) return const [];

  final int rows;
  if (portrait) {
    var cols = 1;
    while (cols * (2 * cols + 1) < count) {
      cols++;
    }
    rows = (count / cols).ceil();
  } else {
    var r = 1;
    while (r * (r + 2) < count) {
      r++;
    }
    rows = r;
  }

  final base = count ~/ rows;
  final extra = count % rows;
  return List.generate(rows, (i) => base + (i < extra ? 1 : 0));
}

/// 카드 안 글자·사진을 키우는 배율. 600×430 칸을 1 로 보고, 한 화면의 카드는
/// 가장 많이 든 줄의 칸 크기로 함께 잰다 — 덜 든 줄의 넓은 카드만 글자가 커지면 들쭉날쭉하다.
double entranceCardScale({
  required double width,
  required double height,
  required List<int> rowCounts,
  required double gap,
}) {
  if (rowCounts.isEmpty || width <= 0 || height <= 0) return 1.0;
  final maxCols = rowCounts.reduce(math.max);
  final rows = rowCounts.length;
  final cellW = (width - gap * (maxCols - 1)) / maxCols;
  final cellH = (height - gap * (rows - 1)) / rows;
  return math.min(cellW / 600, cellH / 430).clamp(0.45, 2.0).toDouble();
}
