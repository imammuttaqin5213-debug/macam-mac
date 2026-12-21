"""Makes the Dark, Clear and Tinted icons again from the normal ones."""
from concurrent.futures import ProcessPoolExecutor
import buat_ikon

if __name__ == "__main__":
    with ProcessPoolExecutor(6) as p:
        list(p.map(buat_ikon.styles, sorted(buat_ikon.I)))
