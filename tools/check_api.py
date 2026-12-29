"""Makes sure that everything the program asks of .NET is there on a real Windows.

    python3 tools/check_api.py out/PanelPK.exe <folder with the reference assemblies of 4.7.2> [more folders…]

A compiler that is given another library than the one of Windows may choose methods Windows does not have; such a
program starts, and stops at the first of them. Needs: pip install dnfile
"""
import collections, os, sys
import dnfile

TYPES = {1: 'void', 2: 'bool', 3: 'char', 4: 'i1', 5: 'u1', 6: 'i2', 7: 'u2', 8: 'i4', 9: 'u4', 10: 'i8', 11: 'u8', 12: 'r4', 13: 'r8', 14: 'string', 0x16: 'typedref', 0x18: 'i', 0x19: 'u', 0x1c: 'object'}


def text(x):
    return str(x) if x is not None else ''


class Module:
    def __init__(self, path):
        self.pe = dnfile.dnPE(path)
        self.t = self.pe.net.mdtables
        self.name = text(self.t.Assembly.rows[0].Name) if self.t.Assembly else os.path.basename(path)
        self.outer = {}
        for n in (self.t.NestedClass.rows if self.t.NestedClass else []):
            self.outer[n.NestedClass.row_index] = n.EnclosingClass.row_index

    def rows(self, name):
        t = getattr(self.t, name, None)
        return t.rows if t else []

    def defined(self, i):
        r = self.rows('TypeDef')[i - 1]
        own = (text(r.TypeNamespace) + '.' if text(r.TypeNamespace) else '') + text(r.TypeName)
        return self.defined(self.outer[i]) + '/' + own if i in self.outer else own

    def named(self, table, i):
        """The full name of a type, wherever it is written down."""
        if table == 'TypeDef': return self.defined(i)
        if table == 'TypeRef':
            r = self.rows('TypeRef')[i - 1]
            own = (text(r.TypeNamespace) + '.' if text(r.TypeNamespace) else '') + text(r.TypeName)
            s = r.ResolutionScope
            return self.named('TypeRef', s.row_index) + '/' + own if s is not None and s.table.name == 'TypeRef' else own
        return self.type(bytes(self.blob(self.rows('TypeSpec')[i - 1].Signature)), 0)[0]

    @staticmethod
    def blob(b):
        return b.value if hasattr(b, 'value') else b

    @staticmethod
    def number(b, i):
        if b[i] < 0x80: return b[i], i + 1
        if b[i] < 0xC0: return (b[i] & 0x3F) << 8 | b[i + 1], i + 2
        return (b[i] & 0x1F) << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3], i + 4

    def token(self, b, i):
        n, i = self.number(b, i)
        return self.named(('TypeDef', 'TypeRef', 'TypeSpec')[n & 3], n >> 2), i

    def type(self, b, i):
        c = b[i]; i += 1
        if c in TYPES: return TYPES[c], i
        if c in (0x11, 0x12): return self.token(b, i)
        if c in (0x0F, 0x10, 0x1D, 0x45):
            of, i = self.type(b, i); return of + {0x0F: '*', 0x10: '&', 0x1D: '[]', 0x45: '!'}[c], i
        if c in (0x13, 0x1E):
            n, i = self.number(b, i); return ('T' if c == 0x13 else 'M') + str(n), i
        if c == 0x15:
            of, i = self.type(b, i); n, i = self.number(b, i); a = []
            for _ in range(n): x, i = self.type(b, i); a.append(x)
            return of + '<' + ','.join(a) + '>', i
        if c == 0x14:
            of, i = self.type(b, i); rank, i = self.number(b, i)
            for _ in range(2):
                n, i = self.number(b, i)
                for _ in range(n): _, i = self.number(b, i)
            return of + '[' + ',' * (rank - 1) + ']', i
        if c in (0x1F, 0x20): _, i = self.token(b, i); return self.type(b, i)
        raise ValueError(hex(c))

    def signature(self, raw):
        b = bytes(self.blob(raw)); how = b[0]
        if how == 6: return 'field ' + self.type(b, 1)[0]
        i, generic = 1, 0
        if how & 0x10: generic, i = self.number(b, i)
        n, i = self.number(b, i); back, i = self.type(b, i); a = []
        for _ in range(n):
            if b[i] == 0x41: break
            x, i = self.type(b, i); a.append(x)
        return f"{'its ' if how & 0x20 else ''}{back}({', '.join(a)})" + (f' of {generic}' if generic else '')


def main(program, folders):
    known, has, forwards = {}, collections.defaultdict(set), collections.defaultdict(set)
    for folder in folders:
        for f in sorted(os.listdir(folder)):
            if not f.lower().endswith('.dll'): continue
            try: m = Module(f'{folder}/{f}')
            except Exception as e: print('   not read:', f, e); continue
            for x in m.rows('ExportedType'): forwards[m.name].add((text(x.TypeNamespace) + '.' if text(x.TypeNamespace) else '') + text(x.TypeName))
            for i, r in enumerate(m.rows('TypeDef'), 1):
                n = m.defined(i); has[m.name].add(n)
                if n in known: continue
                e = r.Extends
                known[n] = dict(base=m.named(e.table.name, e.row_index).split('<')[0] if e is not None and e.row_index else None,
                                members={(text(x.row.Name), m.signature(x.row.Signature)) for x in list(r.MethodList) + list(r.FieldList)})
    p = Module(program); bad = 0; checked = 0
    for i, r in enumerate(p.rows('TypeRef'), 1):
        s = r.ResolutionScope
        if s is None or s.table.name != 'AssemblyRef': continue
        a, n = text(s.row.Name), p.named('TypeRef', i); checked += 1
        if a not in has: print('no such library:', a); bad += 1
        elif n not in has[a] and n not in forwards[a]: print(f'no such type in {a}: {n}'); bad += 1
    for m in p.rows('MemberRef'):
        c = m.Class
        if c.table.name not in ('TypeRef', 'TypeSpec'): continue
        of = p.named(c.table.name, c.row_index).split('<')[0]
        if of.endswith(']') or '`' in of and of not in known and of.split('/')[0] not in known: continue  # an array makes its own methods
        want = (text(m.Name), p.signature(m.Signature)); checked += 1; at = of
        while at in known and want not in known[at]['members']: at = known[at]['base']
        if at not in known: print(f'no such member: {of}.{want[0]}  {want[1]}'); bad += 1
    print(f'{checked} types and members checked, {bad} missing')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1], sys.argv[2:]))
