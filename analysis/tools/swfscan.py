import sys, zlib, struct, collections
sys.stdout.reconfigure(encoding="utf-8")
b = open(sys.argv[1], "rb").read()
u = zlib.decompress(b[8:]) if b[:3] == b"CWS" else b[8:]
nb = u[0] >> 3
p = (5 + nb * 4 + 7) // 8
print("fps", u[p + 1], "frames", struct.unpack_from("<H", u, p + 2)[0])
p += 4
tags = collections.Counter()
abcs = []
while p < len(u):
    h = struct.unpack_from("<H", u, p)[0]; p += 2
    t, n = h >> 6, h & 63
    if n == 63:
        n = struct.unpack_from("<I", u, p)[0]; p += 4
    d = u[p:p + n]; p += n
    tags[t] += 1
    if t == 76:
        c = struct.unpack_from("<H", d)[0]; q = 2
        print("== symbols", c)
        for _ in range(c):
            i = struct.unpack_from("<H", d, q)[0]; e = d.index(0, q + 2)
            print(i, d[q + 2:e].decode("utf-8", "replace")); q = e + 1
    if t == 77:
        print("== metadata", d.decode("utf-8", "replace"))
    if t == 82:
        abcs.append(d[d.index(0, 4) + 1:])
    if t == 0:
        break
print("== tags", dict(tags))

def u30(d, q):
    r = s = 0
    while True:
        x = d[q]; q += 1
        r |= (x & 127) << s; s += 7
        if x < 128 or s >= 35:
            return r, q
for a in abcs:
    q = 4
    for _ in range(2):
        n, q = u30(a, q)
        for _ in range(max(0, n - 1)):
            _, q = u30(a, q)
    n, q = u30(a, q); q += 8 * max(0, n - 1)
    n, q = u30(a, q)
    print("== abc", len(a), "strings", n)
    out = []
    for _ in range(max(0, n - 1)):
        l, q = u30(a, q); out.append(a[q:q + l].decode("utf-8", "replace")); q += l
    print(" | ".join(s.replace("\n", "\\n")[:300] for s in out))
