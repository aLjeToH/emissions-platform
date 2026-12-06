import { useQuery } from '@tanstack/react-query'
import { api, unwrap } from './client'

// Reference lists change only with new data, so they are cached for the whole session.
const forever = { staleTime: Infinity, gcTime: Infinity } as const

export function useYears() {
  return useQuery({
    queryKey: ['years'],
    queryFn: () => unwrap(api.GET('/api/v1/years')),
    ...forever,
  })
}

export function useCountries() {
  return useQuery({
    queryKey: ['countries'],
    queryFn: () => unwrap(api.GET('/api/v1/countries')),
    ...forever,
  })
}

export function usePollutants() {
  return useQuery({
    queryKey: ['pollutants'],
    queryFn: () => unwrap(api.GET('/api/v1/pollutants')),
    ...forever,
  })
}

export function useSectors() {
  return useQuery({
    queryKey: ['sectors'],
    queryFn: () => unwrap(api.GET('/api/v1/sectors')),
    ...forever,
  })
}
