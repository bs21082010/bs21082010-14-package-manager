import subprocess, sys, os, pathlib

def test_smoke():
    root = pathlib.Path(__file__).resolve().parents[1]
    cmd = ["bash", "test.sh"]
    r = subprocess.run(cmd, cwd=root, capture_output=True, text=True, timeout=60)
    assert r.returncode == 0, f"command failed: {cmd}\nstdout:\n{r.stdout}\nstderr:\n{r.stderr}"

if __name__ == '__main__':
    test_smoke()
    print('ok')
