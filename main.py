import socket
import sys

def send_assembly(path, host="localhost", port=12345):
    with open(path, "rb") as f:
        data = f.read()
    print("[*] Loaded %d bytes from %s" % (len(data), path))

    s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    s.connect((host, port))
    print("[*] Connected to %s:%d" % (host, port))

    s.sendall(data)
    print("[+] Sent %d bytes" % len(data))

    s.shutdown(socket.SHUT_WR)   # EOF -> tells agent payload is complete
    s.close()
    print("[+] Done")

if __name__ == "__main__":
    send_assembly(sys.argv[1] if len(sys.argv) > 1 else "payload.exe")
