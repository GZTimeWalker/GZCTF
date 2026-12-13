import wasmUrl from '@cap.js/wasm/browser/cap_wasm_bg.wasm?url'
import hashwxUrl from '@cap.js/wasm/browser/hashwx.wasm?url'
import type { CapConfig, CapWidget } from 'cap-widget'
import { forwardRef, RefAttributes, useImperativeHandle, useRef } from 'react'
import type { CaptchaInstance } from '@Components/Captcha'
import { useLanguage } from '@Utils/I18n'

declare module 'react' {
  namespace JSX {
    interface IntrinsicElements {
      'cap-widget': CapConfig & RefAttributes<CapWidget>
    }
  }
}

const nonce = document.getElementById('nonce-container')?.dataset.nonce
window.CAP_SCRIPT_NONCE = nonce
window.CAP_CSS_NONCE = nonce
window.CAP_CUSTOM_WASM_URL = wasmUrl
window.CAP_CUSTOM_HASHWX_URL = hashwxUrl
await import('cap-widget')

const Cap = forwardRef<CaptchaInstance, { endpoint: string }>(({ endpoint }, ref) => {
  const widget = useRef<CapWidget>(null)
  const { language } = useLanguage()

  useImperativeHandle(ref, () => ({
    getToken: async () => {
      const token = widget.current?.token
      return { valid: !!token, token }
    },
    cleanUp: () => widget.current?.reset(),
  }))

  return (
    <cap-widget
      key={`${endpoint}:${language}`}
      ref={widget}
      required
      data-cap-api-endpoint={endpoint}
      data-cap-lang={language}
    />
  )
})

export default Cap
