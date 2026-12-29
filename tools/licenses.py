"""Collects the licences of everything that comes with COCKPIT.

    python3 tools/licenses.py > licenses.txt
"""
import os, sys

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(path):
    with open(f'{HERE}/{path}', encoding='utf-8-sig', errors='replace') as f:
        return f.read().replace('\r\n', '\n').strip()


parts = [
    ('Microsoft Edge WebView2 SDK: Microsoft.Web.WebView2.Core.dll, Microsoft.Web.WebView2.WinForms.dll, WebView2Loader.dll (Microsoft Corporation)',
     'BSD-3-Clause', read('lib/WebView2-LICENSE.txt')),
    ('Exo 2 (The Exo 2 Project Authors)', 'OFL-1.1', read('web/fonts/OFL.txt')),
    ('Rubik (The Rubik Project Authors)', 'OFL-1.1', read('web/fonts/OFL-Rubik.txt')),
    ('Phosphor Icons', 'MIT', read('ui/node_modules/@phosphor-icons/core/LICENSE')),
    ('Svelte', 'MIT', read('ui/node_modules/svelte/LICENSE.md')),
]

out = ['COCKPIT', '', 'COCKPIT includes the open-source components listed here, each under its own licence. Many thanks to their authors.', '', '']
out += [f'{name}  ({licence})' for name, licence, _ in parts]
for name, _, text in parts:
    out += ['', '', '=' * 78, name, '=' * 78, '', text]
# Notepad is what opens this
sys.stdout.buffer.write(b'\xef\xbb\xbf' + '\r\n'.join('\n'.join(out).split('\n')).encode() + b'\r\n')
