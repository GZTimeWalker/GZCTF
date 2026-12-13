import { showNotification } from '@mantine/notifications'
import { mdiClose } from '@mdi/js'
import { Icon } from '@mdi/react'
import { forwardRef, useCallback, useEffect, useId, useImperativeHandle, useMemo, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { CaptchaInstance, CaptchaResult } from '@Components/Captcha'
import { loadScript } from '@Utils/Script'
import '@Styles/AliyunCaptcha.css'

const AliyunCaptchaScript = 'https://o.alicdn.com/captcha-frontend/aliyunCaptcha/AliyunCaptcha.js'

let aliyunInitQueue: Promise<void> = Promise.resolve()

const runSerializedInit = (task: () => Promise<void>): Promise<void> => {
  const result = aliyunInitQueue.then(task)
  aliyunInitQueue = result.catch(() => {})
  return result
}

interface AliyunCaptchaError {
  code?: string
  msg?: string
}

interface AliyunCaptchaInstance {
  show?: () => void
  hide?: () => void
  refresh?: () => void
  startTracelessVerification?: () => void
}

interface AliyunCaptchaOptions {
  SceneId: string
  mode: 'popup' | 'embed'
  element: string
  button: string
  success: (captchaVerifyParam: string) => void
  fail?: (result: unknown) => void
  getInstance?: (instance: AliyunCaptchaInstance) => void
  language?: string
  delayBeforeSuccess?: boolean
  onClose?: (reason: string) => void
  onError?: (errorInfo: AliyunCaptchaError) => void
}

declare global {
  interface Window {
    AliyunCaptchaConfig?: {
      region: string
      prefix: string
    }
    initAliyunCaptcha?: (options: AliyunCaptchaOptions) => Promise<void>
  }
}

interface AliyunCaptchaProps {
  action: string
  region: string
  prefix: string
  sceneId: string
}

const mapLanguage = (language?: string) => {
  const normalized = (language ?? 'en').toLowerCase()
  if (normalized.startsWith('zh-tw') || normalized.startsWith('zh-hk')) {
    return 'tw'
  }
  if (normalized.startsWith('zh')) {
    return 'cn'
  }
  if (normalized.startsWith('id')) {
    return 'in'
  }
  const short = normalized.split('-')[0]
  return [
    'cn',
    'tw',
    'en',
    'ar',
    'de',
    'es',
    'fr',
    'in',
    'it',
    'ja',
    'ko',
    'pt',
    'ru',
    'ms',
    'th',
    'tr',
    'vi',
  ].includes(short)
    ? short
    : 'en'
}

export const AliyunCaptcha = forwardRef<CaptchaInstance, AliyunCaptchaProps>((props, ref) => {
  const { action, region, prefix, sceneId } = props
  const { t, i18n } = useTranslation()

  const uid = useId().replace(/[^a-zA-Z0-9_-]/g, '')
  const elementId = `aliyun-captcha-element-${action}-${uid}`
  const buttonId = `aliyun-captcha-button-${action}-${uid}`

  const mountedRef = useRef(false)
  const instanceRef = useRef<AliyunCaptchaInstance | null>(null)
  const tokenRef = useRef<string | null>(null)
  const initRef = useRef<Promise<void> | null>(null)
  const pendingRef = useRef<Promise<CaptchaResult> | null>(null)
  const pendingResolveRef = useRef<((result: CaptchaResult) => void) | null>(null)

  const language = useMemo(() => mapLanguage(i18n.language), [i18n.language])

  const reportError = useCallback(() => {
    if (!mountedRef.current) {
      return
    }
    showNotification({
      color: 'red',
      title: t('common.error.encountered'),
      message: t('common.error.try_later'),
      icon: <Icon path={mdiClose} size={1} />,
    })
  }, [t])

  const settle = useCallback((result: CaptchaResult) => {
    const resolve = pendingResolveRef.current
    pendingResolveRef.current = null
    pendingRef.current = null
    resolve?.(result)
  }, [])

  const initialize = useCallback(async () => {
    window.AliyunCaptchaConfig = { region, prefix }

    const nonce = document.getElementById('nonce-container')?.getAttribute('data-nonce') ?? undefined
    await loadScript(AliyunCaptchaScript, nonce)

    const initAliyunCaptcha = window.initAliyunCaptcha
    if (typeof initAliyunCaptcha !== 'function') {
      throw new Error('AliyunCaptcha is not available')
    }

    await runSerializedInit(async () => {
      window.AliyunCaptchaConfig = { region, prefix }
      instanceRef.current = null
      await initAliyunCaptcha({
        SceneId: sceneId,
        mode: 'popup',
        element: `#${elementId}`,
        button: `#${buttonId}`,
        success: (captchaVerifyParam) => {
          tokenRef.current = captchaVerifyParam
          settle({ valid: true, token: captchaVerifyParam })
        },
        getInstance: (instance) => {
          instanceRef.current = instance
        },
        fail: (result) => {
          console.error('Aliyun captcha verification failed', result)
        },
        onClose: (reason) => {
          if (reason === 'userDismiss') {
            tokenRef.current = null
            settle({ valid: false })
          }
        },
        onError: (errorInfo) => {
          console.error('Aliyun captcha error', errorInfo)
          reportError()
          settle({ valid: false })
        },
        language,
        delayBeforeSuccess: false,
      })
    })
  }, [buttonId, elementId, language, prefix, region, reportError, sceneId, settle])

  const ensureInitialized = useCallback(() => {
    if (initRef.current) {
      return initRef.current
    }

    let tracked: Promise<void>
    tracked = initialize().catch((err) => {
      if (initRef.current === tracked) {
        initRef.current = null
      }
      reportError()
      throw err
    })
    initRef.current = tracked
    return tracked
  }, [initialize, reportError])

  useEffect(() => {
    mountedRef.current = true
    void ensureInitialized().catch(() => {})
    return () => {
      mountedRef.current = false
    }
  }, [ensureInitialized])

  useImperativeHandle(
    ref,
    () => ({
      getToken: async () => {
        if (tokenRef.current) {
          return { valid: true, token: tokenRef.current }
        }
        if (pendingRef.current) {
          return pendingRef.current
        }

        try {
          await ensureInitialized()
        } catch {
          return { valid: false }
        }

        const instance = instanceRef.current
        if (typeof instance?.startTracelessVerification !== 'function') {
          console.error('Aliyun captcha instance is not ready')
          reportError()
          return { valid: false }
        }

        const promise = new Promise<CaptchaResult>((resolve) => {
          pendingResolveRef.current = resolve
        })
        pendingRef.current = promise

        try {
          instance.show?.()
          instance.startTracelessVerification()
        } catch (err) {
          console.error('Failed to start Aliyun traceless verification', err)
          reportError()
          settle({ valid: false })
        }

        return promise
      },
      cleanUp: () => {
        tokenRef.current = null
        settle({ valid: false })
        if (!mountedRef.current) {
          return
        }
        initRef.current = null
        void ensureInitialized().catch(() => {})
      },
    }),
    [ensureInitialized, reportError, settle]
  )

  return (
    <>
      <div id={elementId} />
      <button id={buttonId} type="button" hidden />
    </>
  )
})
