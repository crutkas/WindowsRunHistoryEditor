// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

public interface IRunMruStore
{
    RunMruData Read();

    void Write(RunMruData current, RunMruData next);
}
