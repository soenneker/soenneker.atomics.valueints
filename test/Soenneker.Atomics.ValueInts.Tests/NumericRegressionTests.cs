using System;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Atomics.ValueInts.Tests;

public sealed class NumericRegressionTests
{
    [Test]
    public async ValueTask Repeated_collisions_recompute_from_the_latest_value(CancellationToken cancellationToken)
    {
        var holder = new Holder();
        int calls = 0;

        int result = holder.Value.Accumulate(5, (current, delta) =>
        {
            if (++calls <= 4)
                holder.Value.Increment();

            return current + delta;
        });

        await Assert.That(calls).IsEqualTo(5);
        await Assert.That(result).IsEqualTo((int)9);
        await Assert.That(holder.Value.Read()).IsEqualTo(result);
    }

    [Test]
    public async ValueTask Updates_and_accumulations_preserve_concurrent_writes(CancellationToken cancellationToken)
    {
        var holder = new Holder();
        Parallel.For(0, 8, _ =>
        {
            for (int i = 0; i < 10000; i++)
            {
                holder.Value.Update(static x => x + 1);
                holder.Value.Accumulate(2, static (x, y) => x + y);
                holder.Value.Update(3, static (x, state) => x + state);
            }
        });
        await Assert.That(holder.Value.Read()).IsEqualTo((int)480000);
    }

    [Test]
    public async ValueTask A_failed_exchange_retries_with_the_observed_value(CancellationToken cancellationToken)
    {
        var holder = new Holder();
        int calls = 0;
        int result = holder.Value.Update(2, (original, state) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
                holder.Value.Write(10);
            return original + state;
        });
        await Assert.That(result).IsEqualTo((int)12);
        await Assert.That(calls).IsEqualTo(2);
    }

    [Test]
    public async ValueTask Concurrent_conditional_updates_converge_on_extremes(CancellationToken cancellationToken)
    {
        var holder = new Holder();
        Parallel.For(0, 10000, i => holder.Value.SetIfGreater(i));
        await Assert.That(holder.Value.Read()).IsEqualTo((int)9999);
        Parallel.For(0, 10000, i => holder.Value.SetIfLess(-i));
        await Assert.That(holder.Value.Read()).IsEqualTo((int)(-9999));
        await Assert.That(() => holder.Value.Update(1, (Func<int, int, int>)null!)).Throws<ArgumentNullException>();
    }

    private sealed class Holder
    {
        public ValueAtomicInt Value = new();
    }
}
