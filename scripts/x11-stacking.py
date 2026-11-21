"""Root stacking check for the optional live overlay smoke test (Python 3 + libX11)."""

import ctypes as C
import json
import sys

x11 = C.CDLL("libX11.so.6")
Window = C.c_ulong
x11.XOpenDisplay.argtypes = [C.c_char_p]
x11.XOpenDisplay.restype = C.c_void_p
x11.XQueryTree.argtypes = [
    C.c_void_p, Window, C.POINTER(Window), C.POINTER(Window),
    C.POINTER(C.POINTER(Window)), C.POINTER(C.c_uint),
]
x11.XFree.argtypes = [C.c_void_p]
x11.XCloseDisplay.argtypes = [C.c_void_p]
display = x11.XOpenDisplay(None)
if not display:
    raise RuntimeError("Cannot open X11 display")


def tree(window):
    root, parent = Window(), Window()
    children, count = C.POINTER(Window)(), C.c_uint()
    if not x11.XQueryTree(display, window, C.byref(root), C.byref(parent),
                          C.byref(children), C.byref(count)):
        raise RuntimeError("Cannot query X11 window")
    try:
        return root.value, parent.value, list(children[:count.value])
    finally:
        if children:
            x11.XFree(children)


def root_child(window):
    while True:
        root, parent, _ = tree(window)
        if parent == root:
            return root, window
        window = parent


try:
    root, overlay = root_child(int(sys.argv[1]))
    _, other = root_child(int(sys.argv[2]))
    _, _, stacking = tree(root)  # XQueryTree lists children bottom to top.
    print(json.dumps({"above": stacking.index(overlay) > stacking.index(other)}))
finally:
    x11.XCloseDisplay(display)
