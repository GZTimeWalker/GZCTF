const loaders = new Map<string, Promise<void>>()

export const loadScript = (src: string, nonce?: string): Promise<void> => {
  const existing = loaders.get(src)
  if (existing) {
    return existing
  }

  const loader = new Promise<void>((resolve, reject) => {
    const script = document.createElement('script')
    script.src = src
    script.async = true
    if (nonce) {
      script.setAttribute('nonce', nonce)
    }
    script.onload = () => resolve()
    script.onerror = () => {
      loaders.delete(src)
      script.remove()
      reject(new Error(`Failed to load script: ${src}`))
    }
    document.head.appendChild(script)
  })

  loaders.set(src, loader)
  return loader
}
