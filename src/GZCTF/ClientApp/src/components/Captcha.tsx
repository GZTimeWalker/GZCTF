import { Box, BoxProps, Skeleton, useMantineColorScheme } from '@mantine/core'
import { Turnstile, TurnstileInstance } from '@marsidev/react-turnstile'
import { forwardRef, lazy, Suspense, useImperativeHandle, useRef } from 'react'
import { HashPow } from '@Components/HashPow'
import { useCaptchaConfig } from '@Hooks/useConfig'
import { CaptchaProvider } from '@Api'

const Cap = lazy(() => import('@Components/Cap'))

interface CaptchaProps extends BoxProps {
  action: string
}

export interface CaptchaResult {
  valid: boolean
  token?: string | null
}

export interface CaptchaInstance {
  getToken: () => Promise<CaptchaResult>
  cleanUp?: (success?: boolean) => void
}

export const useCaptchaRef = () => {
  const captchaRef = useRef<CaptchaInstance>(null)

  const getToken = async () => {
    const res = await captchaRef.current?.getToken()
    return res ?? { valid: false }
  }

  const cleanUp = (success?: boolean) => {
    captchaRef.current?.cleanUp?.(success)
  }

  return { captchaRef, getToken, cleanUp } as const
}

export const Captcha = forwardRef<CaptchaInstance, CaptchaProps>((props, ref) => {
  const { action, ...others } = props

  const { info, error } = useCaptchaConfig()
  const { colorScheme } = useMantineColorScheme()
  const type = info?.type ?? CaptchaProvider.None

  const backendRef = useRef<CaptchaInstance>(null)

  const turnstileRef = useRef<TurnstileInstance>(null)

  const nonce = document.getElementById('nonce-container')?.getAttribute('data-nonce') ?? undefined

  useImperativeHandle(
    ref,
    () => ({
      getToken: async () => {
        if (error || !info) {
          return { valid: false }
        }

        if (type === CaptchaProvider.HashPow || type === CaptchaProvider.Cap) {
          return backendRef.current?.getToken() ?? { valid: false }
        }

        if (!info.siteKey || type === CaptchaProvider.None) {
          return { valid: true }
        }

        // cloudflare turnstile
        const token = turnstileRef.current?.getResponse()
        return { valid: !!token, token }
      },
      cleanUp: (success?: boolean) => {
        backendRef.current?.cleanUp?.(success)
        turnstileRef.current?.reset()
      },
    }),
    [error, info, type]
  )

  if (type === CaptchaProvider.HashPow) {
    return <HashPow ref={backendRef} />
  }

  if (type === CaptchaProvider.Cap) {
    return (
      <Box {...others}>
        {info?.capEndpoint && !error && (
          <Suspense fallback={<Skeleton width={260} height={58} />}>
            <Cap ref={backendRef} endpoint={info.capEndpoint} />
          </Suspense>
        )}
      </Box>
    )
  }

  if (error || !info?.siteKey || type === CaptchaProvider.None) {
    return <Box {...others} />
  }

  return (
    <Box {...others}>
      <Turnstile
        ref={turnstileRef}
        siteKey={info.siteKey}
        options={{
          theme: colorScheme,
          action,
        }}
        scriptOptions={{
          nonce,
        }}
      />
    </Box>
  )
})
