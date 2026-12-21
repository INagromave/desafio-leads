import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { leadsApi, type InvitedLead, type LeadDecision } from '../api/leads'

export const leadKeys = {
  all: ['leads'] as const,
  invited: ['leads', 'invited'] as const,
  accepted: ['leads', 'accepted'] as const,
}

export function useInvitedLeads() {
  return useQuery({ queryKey: leadKeys.invited, queryFn: leadsApi.invited })
}

export function useAcceptedLeads() {
  return useQuery({ queryKey: leadKeys.accepted, queryFn: leadsApi.accepted })
}

interface DecideVariables {
  id: number
  decision: LeadDecision
}

/**
 * Accept or decline a lead. The card leaves the Invited list immediately (optimistic update);
 * if the API refuses, the list is restored and the error is exposed for the UI to show.
 */
export function useDecideLead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: ({ id, decision }: DecideVariables) => leadsApi.decide(id, decision),

    onMutate: async ({ id }) => {
      await queryClient.cancelQueries({ queryKey: leadKeys.invited })
      const previous = queryClient.getQueryData<InvitedLead[]>(leadKeys.invited)
      queryClient.setQueryData<InvitedLead[]>(leadKeys.invited, (leads) =>
        leads?.filter((lead) => lead.id !== id),
      )
      return { previous }
    },

    onError: (_error, _variables, context) => {
      if (context?.previous) {
        queryClient.setQueryData(leadKeys.invited, context.previous)
      }
    },

    // Both tabs can change (accepted price, a lead decided elsewhere): refetch from the server.
    onSettled: () => queryClient.invalidateQueries({ queryKey: leadKeys.all }),
  })
}
