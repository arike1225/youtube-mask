"""확장프로그램 아이콘(PNG 3종)을 exe 용 .ico 파일 하나로 묶습니다.

외부 라이브러리 없이 ICO 컨테이너를 직접 만듭니다.
Vista 이상은 ICO 안에 PNG 를 그대로 넣는 방식을 지원합니다.

사용법: python make_ico.py <출력.ico> <입력1.png> <입력2.png> ...
"""

import struct
import sys
import os


def png_size(data):
    """PNG 헤더(IHDR)에서 가로/세로를 읽습니다."""
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("PNG 파일이 아닙니다")
    width, height = struct.unpack(">II", data[16:24])
    return width, height


def build(out_path, png_paths):
    images = []
    for p in png_paths:
        with open(p, "rb") as f:
            data = f.read()
        w, h = png_size(data)
        images.append((w, h, data))

    # 작은 것부터 넣습니다.
    images.sort(key=lambda i: i[0])

    count = len(images)
    header = struct.pack("<HHH", 0, 1, count)          # reserved, type=icon, count
    offset = 6 + 16 * count

    entries = b""
    body = b""
    for w, h, data in images:
        entries += struct.pack(
            "<BBBBHHII",
            0 if w >= 256 else w,   # 256 은 0 으로 표기
            0 if h >= 256 else h,
            0,                      # 팔레트 색 수 (트루컬러면 0)
            0,                      # reserved
            1,                      # color planes
            32,                     # bits per pixel
            len(data),
            offset,
        )
        body += data
        offset += len(data)

    with open(out_path, "wb") as f:
        f.write(header + entries + body)

    return out_path, count, os.path.getsize(out_path)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(1)
    path, n, size = build(sys.argv[1], sys.argv[2:])
    print("ICO 생성 완료: %s (%d개 이미지, %d bytes)" % (path, n, size))
