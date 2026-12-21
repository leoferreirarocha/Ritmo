; Ritmo | automatically generated example
; NASM x86-64 | square() returns its result in EAX
section .text
global square
square:
    mov eax, 10
    imul eax, eax
    ret
