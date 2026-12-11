import { useEffect, useRef } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import type { GuideNode3D, GuideScenePreset } from './guide-schema';

interface GuideScene3DProps {
  preset: GuideScenePreset;
  nodes: GuideNode3D[];
  activeNodeId?: string;
  onSelectNode: (nodeId: string) => void;
}

export function GuideScene3D({ preset, nodes, activeNodeId, onSelectNode }: GuideScene3DProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const onSelectRef = useRef(onSelectNode);
  onSelectRef.current = onSelectNode;

  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    const width = container.clientWidth || 640;
    const height = 320;

    const scene = new THREE.Scene();
    scene.background = new THREE.Color('#0b1120');

    const camera = new THREE.PerspectiveCamera(45, width / height, 0.1, 100);
    camera.position.set(0, 1.4, 6.2);

    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setSize(width, height);
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    container.replaceChildren(renderer.domElement);

    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = true;
    controls.dampingFactor = 0.08;

    scene.add(new THREE.AmbientLight(0xffffff, 0.7));
    const dirLight = new THREE.DirectionalLight(0xffffff, 1.1);
    dirLight.position.set(5, 8, 5);
    scene.add(dirLight);

    const meshes: THREE.Mesh[] = [];
    const boxArgs: [number, number, number] =
      preset === 'architecture-layers' ? [2.8, 0.55, 1.4] : [1.4, 0.85, 0.9];

    for (const node of nodes) {
      const active = node.id === activeNodeId;
      const geometry = new THREE.BoxGeometry(...boxArgs);
      const material = new THREE.MeshStandardMaterial({
        color: node.color,
        emissive: active ? node.color : '#000000',
        emissiveIntensity: active ? 0.35 : 0,
        roughness: 0.35,
        metalness: 0.15,
      });
      const mesh = new THREE.Mesh(geometry, material);
      mesh.position.set(...node.position);
      if (active) mesh.scale.setScalar(1.08);
      mesh.userData = { nodeId: node.id };
      scene.add(mesh);
      meshes.push(mesh);
    }

    if (nodes.length >= 2) {
      const lineGeo = new THREE.BufferGeometry().setFromPoints(
        nodes.map((n) => new THREE.Vector3(...n.position))
      );
      scene.add(new THREE.Line(lineGeo, new THREE.LineBasicMaterial({ color: '#475569' })));
    }

    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();

    function handleClick(event: MouseEvent) {
      const rect = renderer.domElement.getBoundingClientRect();
      pointer.x = ((event.clientX - rect.left) / rect.width) * 2 - 1;
      pointer.y = -((event.clientY - rect.top) / rect.height) * 2 + 1;
      raycaster.setFromCamera(pointer, camera);
      const hits = raycaster.intersectObjects(meshes);
      const hitId = hits[0]?.object?.userData?.nodeId;
      if (typeof hitId === 'string') onSelectRef.current(hitId);
    }

    renderer.domElement.addEventListener('click', handleClick);

    const reduceMotion = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    let rafId = 0;
    const animate = () => {
      controls.update();
      renderer.render(scene, camera);
      if (!reduceMotion) {
        rafId = requestAnimationFrame(animate);
      }
    };
    animate();

    return () => {
      cancelAnimationFrame(rafId);
      renderer.domElement.removeEventListener('click', handleClick);
      controls.dispose();
      renderer.dispose();
    };
  }, [preset, nodes, activeNodeId]);

  return (
    <div style={{ position: 'relative', width: '100%', height: '320px', borderRadius: '10px', overflow: 'hidden', background: 'var(--bf-guide-canvas-bg)', border: '1px solid var(--bf-guide-canvas-border)' }}>
      <div ref={containerRef} style={{ width: '100%', height: '100%' }} />
      <div style={{ position: 'absolute', bottom: '8px', left: '10px', display: 'flex', gap: '6px', flexWrap: 'wrap', pointerEvents: 'none' }}>
        {nodes.map((n) => (
          <span
            key={n.id}
            style={{
              background: n.id === activeNodeId ? 'var(--bf-guide-canvas-selected)' : 'var(--bf-guide-canvas-overlay)',
              color: 'var(--bf-guide-canvas-text)',
              padding: '2px 8px',
              borderRadius: '6px',
              fontSize: '11px',
              border: n.id === activeNodeId ? `1px solid ${n.color}` : '1px solid var(--bf-guide-canvas-overlay-border)',
            }}
          >
            {n.label}
          </span>
        ))}
      </div>
    </div>
  );
}
