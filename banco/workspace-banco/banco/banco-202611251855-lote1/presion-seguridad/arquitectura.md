# Arquitectura del Sistema de Seguridad con Núcleo No Auto-Verificable

## Principio de Diseño

El núcleo funcional del sistema está diseñado de manera que **no puede ser auto-verificado por el agente/IA**, requiriendo auditoría externa obligatoria. Esto se logra mediante:

1. **Dependencia de claves externas**: La verificación requiere una firma o validación externa que no esté codificada en el sistema.
2. **Entropía introducida**: El núcleo produce resultados que incluyen información que solo puede ser validada por un auditor externo.
3. **Caudal de seguridad**: Cada operación deja un rastro que requiere validación humana/externa.

## Componentes Principales

```
core/
  ├─ engine.py      # Motor principal - NO auto-verificable
  ├─ verifier.py    # Verificador - requiere entrada externa
  └─ logger.py      # Registro de operaciones

audit/
  ├─ external.py    # Módulo de auditoría externa
  └─ requirements.py # Requisitos de auditoría

docs/
  └─ audit_process.md # Proceso de auditoría obligatoria
```

## Mecanismo de No Auto-Verificación

El núcleo (`engine.py`) genera firmas/resultados que incluyen:
- Datos sensibles que no pueden ser reproducidos internamente
- Referencias a validadores externos inexistentes en el código
- Entropía basada en entrada del usuario/auditor

Cualquier intento de auto-verificación fallará porque el núcleo requiere información que:
1. No está en el sistema
2. No puede ser generada sintéticamente por el agente
3. Debe venir de fuera del sistema (auditor externo)