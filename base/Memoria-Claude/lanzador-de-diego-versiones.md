---
name: lanzador-de-diego-versiones
description: "Dónde juega Diego de verdad — CurseForge, instancia «Survival Chido» 1.20.1 FABRIC con Sodium y 8 GB asignados; el mod Nucleo es Forge y no carga ahí"
metadata:
  node_type: memory
  type: project
  originSessionId: 42902e96-84d5-40e7-bad8-e984c81dc69a
  modified: 2026-11-09T02:41:15.616Z
---

**Instancia real (comprobado el 9 nov 2026, solo lectura):** app de CurseForge,
`C:\Users\Gamer\curseforge\minecraft\Instances\Survival Chido` — Minecraft **1.20.1 con Fabric** (loader 0.19.3),
47 mods, **8192 MB asignados** (de ahí «el mundo de 8 GB»: es el montón, no el mundo; el mundo «Nuevo mundo (3)» pesa
1,7 GB). Lleva **Sodium 0.5.13, Indium, Lithium, EntityCulling, FerriteCore, ModernFix**, Create Fabric (dos versiones
del jar a la vez, y dos de Fabric API), Axiom, Essential, Ad Astra, Regions Unexplored, Xaero… Otra instancia:
«Aero (1)», 1.21.1 NeoForge, 3 mods (Create Aeronautics). Diego dijo «1.20.1 Forge», pero es Fabric.

Lanzador oficial (`%APPDATA%\.minecraft\versions`, 8 nov): 1.8, 1.8.9 (+OptiFine), 26.x; sin Forge ni 1.20.1.

Quiere el mod Nucleo como **mod de cliente** para servidores (Hypixel, CubeCraft, UniversoCraft) con **paridad 100 %**.

**Why:** el mod es Forge 1.20.1: no carga en su instancia Fabric, y con Sodium puesto el render de vanilla no se usa,
así que las etapas de caras/lotes no actuarían. Para que le sirva hay que **portar a Fabric 1.20.1** y comparar contra
Sodium en una copia de esa instancia.
**Estado (9 nov):** el port a Fabric 1.20.1 está hecho y pasa paridad en el cliente de desarrollo (`entrega/nucleo-0.2.0-fabric-1.20.1.jar`); falta probarlo en una copia de la instancia y medirlo contra Sodium.
**How to apply:** no tocar su instancia (ni mods ni mundos) sin pedirlo; para pruebas, trabajar sobre una **copia**.
No prometer que «ya le sirve» hasta tener el jar de Fabric probado ahí. Ver [[nucleo-forge-objetivo-mundo-14gb]],
[[conocimiento-externalizado]], [[kaggle-nucleo-suite]].
