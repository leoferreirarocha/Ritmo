; Ritmo | exemplo gerado automaticamente
; NASM x86-64 | quadrado() retorna o resultado em EAX
section .text
global quadrado
quadrado:
    mov eax, 1
    imul eax, eax
    ret
