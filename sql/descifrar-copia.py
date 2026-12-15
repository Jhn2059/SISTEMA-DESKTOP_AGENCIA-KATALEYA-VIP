"""Descifra una copia semanal de Kataleya y deja el .zip con un CSV por tabla.

Uso:
  - Formato actual (KTLY2): python descifrar-copia.py kataleya-copia-2026-12-13-0130.cifrada "<Copias:Clave en base64>"
  - Formato anterior (KTLY1): python descifrar-copia.py kataleya-copia-2026-10-25-0301.cifrada "<Copia:ClaveDeCifrado>"
Necesita: pip install cryptography
"""
import base64
import hashlib
import sys

from cryptography.hazmat.primitives.ciphers.aead import AESGCM

CABECERA_V1 = b"KTLY1"
CABECERA_V2 = b"KTLY2"
ITERACIONES_V1 = 200_000


def descifrar(contenido: bytes, clave: str) -> bytes:
    if contenido.startswith(CABECERA_V2):
        resto = contenido[len(CABECERA_V2):]
        nonce, etiqueta, cifrado = resto[:12], resto[12:28], resto[28:]
        llave = base64.b64decode(clave.strip())
        if len(llave) != 32:
            raise ValueError("La clave para KTLY2 debe tener 32 bytes en base64.")
        return AESGCM(llave).decrypt(nonce, cifrado + etiqueta, None)

    if contenido.startswith(CABECERA_V1):
        resto = contenido[len(CABECERA_V1):]
        sal, nonce, etiqueta, cifrado = resto[:16], resto[16:28], resto[28:44], resto[44:]
        llave = hashlib.pbkdf2_hmac("sha256", clave.encode("utf-8"), sal, ITERACIONES_V1, 32)
        return AESGCM(llave).decrypt(nonce, cifrado + etiqueta, None)

    raise ValueError("El archivo no es una copia de Kataleya.")


if __name__ == "__main__":
    archivo, clave = sys.argv[1], sys.argv[2]
    with open(archivo, "rb") as entrada:
        datos = descifrar(entrada.read(), clave)
    destino = archivo.rsplit(".", 1)[0] + ".zip"
    with open(destino, "wb") as salida:
        salida.write(datos)
    print(f"Copia descifrada en {destino}")
