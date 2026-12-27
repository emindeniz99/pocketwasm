# Types beside names are for tools. Here each of them is one thing that takes [..].
class _Any:
    def __getitem__(self, x):
        return self

    def __call__(self, *a, **k):
        return a[-1] if a else self


_any = _Any()
TYPE_CHECKING = False


def cast(type, value):
    return value


def __getattr__(name):
    return _any
