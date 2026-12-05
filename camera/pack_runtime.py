import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


def main():
    root, output = map(Path, sys.argv[1:3])
    with ZipFile(output, "w", compression=ZIP_DEFLATED, compresslevel=5) as archive:
        for file in sorted(root.rglob("*")):
            relative = file.relative_to(root)
            if not file.is_file() or "__pycache__" in relative.parts:
                continue
            archive.write(file, relative.as_posix())


if __name__ == "__main__":
    main()
