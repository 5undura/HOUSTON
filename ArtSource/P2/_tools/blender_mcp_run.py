"""Blender Lab MCP(포트 9876)에 파이썬 코드를 보내 실행. 사용: python3 blender_mcp_run.py <코드파일>
형식: {"type":"execute","code":..., "strict_json":false} + NUL. 코드 안에서 result = {...} (dict) 로 돌려줌"""
import socket, json, sys
def run(code, timeout=600):
    s=socket.create_connection(("127.0.0.1",9876),timeout=timeout)
    s.sendall((json.dumps({"type":"execute","code":code,"strict_json":False})+"\0").encode())
    buf=b""
    while not buf.endswith(b"\0"):
        ch=s.recv(65536)
        if not ch: break
        buf+=ch
    return buf.rstrip(b"\0").decode()
if __name__=="__main__":
    print(run(open(sys.argv[1]).read() if len(sys.argv)>1 else "import bpy\nresult=bpy.app.version_string")[:6000])
